using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shop
{
    /// <summary>
    /// Shopkeepers are holograms: the Businessman model (Resources/Shop/Hologram/Businessman) drawn in see-through
    /// cyan light, projected from a little device hanging above the counter. When you walk up to the shop the
    /// projector's beam flares and the shopkeeper is drawn in from the head down; walk away and they fade out again.
    /// Everything else (talking, the shop window, watching you) is the normal <see cref="Shopkeeper"/>.
    /// Without the model file the shops fall back to the old flesh-and-blood shopkeepers.
    /// </summary>
    public sealed class ShopHologram : MonoBehaviour
    {
        public const string ModelPath = "Shop/Hologram/Businessman";
        /// <summary>Distance at which the shopkeeper beams in, and (larger) at which they fade out again.</summary>
        public const float AppearDistance = 9f, VanishDistance = 12.5f;
        public const float FigureHeight = 1.78f;

        static GameObject _model;
        static bool _looked;
        static Material _figureMat, _beamMat, _glowMat, _metalMat;
        static Mesh _cone, _ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _model = null; _looked = false; }

        /// <summary>The hologram model, or null if the file isn't there (then shops use the old shopkeepers).</summary>
        public static GameObject Model
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    _model = Resources.Load<GameObject>(ModelPath);
                }
                return _model;
            }
        }

        Shopkeeper _keeper;
        readonly List<Renderer> _figure = new List<Renderer>();
        Renderer _beam, _lens, _floorRing;
        MaterialPropertyBlock _mpb;
        float _reveal, _target, _floorY, _topY, _hum;
        bool _want;

        /// <summary>0 = not there, 1 = fully beamed in.</summary>
        public float Reveal => _reveal;
        /// <summary>Beamed in enough to talk to.</summary>
        public bool Present => _reveal > 0.35f;

        static readonly int RevealId = Shader.PropertyToID("_Reveal"), FloorId = Shader.PropertyToID("_FloorY"),
            TopId = Shader.PropertyToID("_TopY"), AlphaId = Shader.PropertyToID("_Alpha");

        /// <summary>
        /// Turns <paramref name="keeper"/>'s body (already spawned from <see cref="Model"/> under it) into a hologram
        /// and hangs the projector from the ceiling (<paramref name="ceiling"/> metres above the floor) above them.
        /// <paramref name="deviceMaterial"/> is the projector's casing (the shop's dark metal).
        /// </summary>
        public static ShopHologram Attach(Shopkeeper keeper, BountyRig rig, float ceiling, Material deviceMaterial)
        {
            EnsureAssets(deviceMaterial);
            var h = keeper.gameObject.AddComponent<ShopHologram>();
            h._keeper = keeper;
            h._mpb = new MaterialPropertyBlock();
            h._floorY = keeper.transform.position.y;
            h._topY = h._floorY + FigureHeight + 0.04f;

            if (rig != null)
            {
                foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    // Teeth and tongue would only show through the face as floating light.
                    if (n.Contains("teeth") || n.Contains("tongue")) { r.enabled = false; continue; }
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _figureMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    h._figure.Add(r);
                }
            }
            h.BuildProjector(ceiling);
            // In the editor (no Update) and before the player is near, show it as it'll be found.
            h._reveal = h._target = Application.isPlaying ? 0f : 1f;
            h.Apply();
            return h;
        }

        // ================================================================== projector

        void BuildProjector(float ceiling)
        {
            var root = new GameObject("Hologram Projector").transform;
            root.SetParent(transform, false);
            float y = Mathf.Clamp(ceiling - 0.3f, FigureHeight + 0.45f, 2.55f);
            root.localPosition = new Vector3(0f, y, 0f);

            // Rod up to the ceiling, the disc-shaped body, fins, the lens underneath.
            float rod = Mathf.Max(0.05f, ceiling - y - 0.06f);
            Part(root, "Rod", PrimitiveType.Cylinder, new Vector3(0f, 0.06f + rod * 0.5f, 0f), Quaternion.identity, new Vector3(0.03f, rod * 0.5f, 0.03f), _metalMat);
            Part(root, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(0.36f, 0.035f, 0.36f), _metalMat);
            Part(root, "Cap", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(0.22f, 0.07f, 0.22f), _metalMat);
            for (int i = 0; i < 3; i++)
            {
                var rot = Quaternion.Euler(0f, i * 120f + 30f, 0f);
                Part(root, "Fin", PrimitiveType.Cube, rot * new Vector3(0f, 0.005f, 0.2f), rot, new Vector3(0.025f, 0.09f, 0.11f), _metalMat);
            }
            _lens = Part(root, "Lens", PrimitiveType.Cylinder, new Vector3(0f, -0.015f, 0f), Quaternion.identity, new Vector3(0.24f, 0.012f, 0.24f), _glowMat);
            Part(root, "Emitter", PrimitiveType.Sphere, new Vector3(0f, -0.03f, 0f), Quaternion.identity, new Vector3(0.08f, 0.05f, 0.08f), _glowMat);

            // The beam down to where the shopkeeper stands, and a ring of light on the floor.
            var beam = new GameObject("Beam");
            beam.transform.SetParent(root, false);
            beam.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            float len = y - 0.04f;
            beam.transform.localScale = new Vector3(1f, len, 1f);
            beam.AddComponent<MeshFilter>().sharedMesh = _cone;
            _beam = beam.AddComponent<MeshRenderer>();
            _beam.sharedMaterial = _beamMat;

            var ring = new GameObject("Floor Ring");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            ring.AddComponent<MeshFilter>().sharedMesh = _ring;
            _floorRing = ring.AddComponent<MeshRenderer>();
            _floorRing.sharedMaterial = _glowMat;

            foreach (var r in new[] { _beam, _floorRing })
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        static Renderer Part(Transform parent, string name, PrimitiveType shape, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = BuiltinMesh(shape);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = mat == _metalMat ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        static readonly Dictionary<PrimitiveType, Mesh> Builtin = new Dictionary<PrimitiveType, Mesh>();

        static Mesh BuiltinMesh(PrimitiveType shape)
        {
            if (Builtin.TryGetValue(shape, out var m) && m != null) return m;
            var tmp = GameObject.CreatePrimitive(shape);
            m = tmp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(tmp); else DestroyImmediate(tmp);
            Builtin[shape] = m;
            return m;
        }

        // ================================================================== shared assets

        static void EnsureAssets(Material deviceMaterial)
        {
            if (_figureMat == null)
            {
                var sh = Resources.Load<Shader>("Shop/Hologram/ShopHologram");
                if (sh == null) sh = Shader.Find("Shop/Hologram");
                _figureMat = new Material(sh) { name = "Shop Hologram", hideFlags = HideFlags.DontSave };
            }
            if (_beamMat == null || _glowMat == null)
            {
                var sh = Resources.Load<Shader>("Shop/Hologram/ShopHoloGlow");
                if (sh == null) sh = Shader.Find("Shop/HoloGlow");
                _beamMat = new Material(sh) { name = "Shop Hologram Beam", hideFlags = HideFlags.DontSave };
                _beamMat.SetColor("_Color", new Color(0.1f, 0.45f, 0.8f, 1f));
                _beamMat.SetFloat("_Fade", 1f);
                _beamMat.SetFloat("_Rings", 1f);
                _glowMat = new Material(sh) { name = "Shop Hologram Glow", hideFlags = HideFlags.DontSave };
                _glowMat.SetColor("_Color", new Color(0.3f, 1.3f, 2.2f, 1f));
            }
            if (_metalMat == null)
            {
                if (deviceMaterial != null) _metalMat = deviceMaterial;
                else
                {
                    var lit = Shader.Find("Universal Render Pipeline/Lit");
                    _metalMat = new Material(lit != null ? lit : Shader.Find("Standard")) { name = "Hologram Projector", hideFlags = HideFlags.DontSave };
                    _metalMat.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.075f));
                    _metalMat.SetFloat("_Metallic", 0.85f);
                    _metalMat.SetFloat("_Smoothness", 0.7f);
                }
            }
            if (_cone == null) _cone = ConeMesh(0.05f, 0.5f, 28);
            if (_ring == null) _ring = RingMesh(0.42f, 0.5f, 48);
        }

        /// <summary>Open cone from y = 0 (radius <paramref name="top"/>) down to y = -1 (radius <paramref name="bottom"/>); uv.y 0 at the top.</summary>
        static Mesh ConeMesh(float top, float bottom, int sides)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float slope = (bottom - top);   // over a height of 1
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var normal = (d + Vector3.up * slope).normalized;
                v.Add(d * top); n.Add(normal); uv.Add(new Vector2(i / (float)sides, 0f));
                v.Add(d * bottom + Vector3.down); n.Add(normal); uv.Add(new Vector2(i / (float)sides, 1f));
                if (i < sides)
                {
                    int k = i * 2;
                    tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
            }
            var m = new Mesh { name = "Hologram Beam", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh RingMesh(float inner, float outer, int sides)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * inner); uv.Add(new Vector2(i / (float)sides, 0f));
                v.Add(d * outer); uv.Add(new Vector2(i / (float)sides, 1f));
                if (i < sides)
                {
                    int k = i * 2;
                    tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                }
            }
            var m = new Mesh { name = "Hologram Floor Ring", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ================================================================== behaviour

        void Update()
        {
            float dt = Time.deltaTime;
            var pc = CityPlayerController.Active;
            bool want = false;
            if (pc != null && pc.playerCamera != null)
            {
                var to = pc.playerCamera.transform.position - transform.position;
                float d = to.magnitude;
                want = d < (_want ? VanishDistance : AppearDistance) && Mathf.Abs(to.y) < 6f;
            }
            if (ShopDialog.Current != null && ShopDialog.Current.Keeper == _keeper) want = true;
            if (ShopWindow.IsOpen && _reveal > 0f) want = true;
            _want = want;
            _target = want ? 1f : 0f;
            // Beams in over about 1.4 s, fades out a little faster.
            _reveal = Mathf.MoveTowards(_reveal, _target, dt / (want ? 1.4f : 0.9f));
            _hum += dt;
            Apply();
        }

        void Apply()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            // The figure: drawn in from the head down, slight ease so the line slows near the feet.
            float r = _reveal >= 1f ? 1f : _reveal <= 0f ? 0f : 1f - (1f - _reveal) * (1f - _reveal);
            _mpb.Clear();
            _mpb.SetFloat(RevealId, r);
            _mpb.SetFloat(FloorId, _floorY);
            _mpb.SetFloat(TopId, _topY);
            _mpb.SetFloat(AlphaId, Mathf.Lerp(0.6f, 1f, r));
            bool show = _reveal > 0.001f;
            foreach (var f in _figure)
            {
                if (f == null) continue;
                if (f.enabled != show) f.enabled = show;
                if (show) f.SetPropertyBlock(_mpb);
            }

            // The beam flares while drawing them in (or out), then settles to a faint shaft while they're there.
            float drawing = Mathf.Sin(Mathf.Clamp01(_reveal) * Mathf.PI);
            float beam = _reveal <= 0.001f ? 0f : (_reveal >= 0.999f ? 0.1f : 0.14f + drawing * 0.5f);
            if (_beam != null)
            {
                bool on = beam > 0.001f;
                if (_beam.enabled != on) _beam.enabled = on;
                if (on)
                {
                    _mpb.Clear();
                    _mpb.SetFloat(AlphaId, beam * (0.92f + 0.08f * Mathf.Sin(_hum * 31f)));
                    _beam.SetPropertyBlock(_mpb);
                }
            }
            // Lens and floor ring: dim standby glow, brighter while projecting.
            float glow = 0.3f + 0.25f * Mathf.Clamp01(_reveal) + 0.7f * drawing;
            if (_lens != null) { _mpb.Clear(); _mpb.SetFloat(AlphaId, glow); _lens.SetPropertyBlock(_mpb); }
            if (_floorRing != null)
            {
                _mpb.Clear();
                _mpb.SetFloat(AlphaId, (0.12f + 0.5f * Mathf.Clamp01(_reveal) + 0.5f * drawing) * (0.85f + 0.15f * Mathf.Sin(_hum * 3f)));
                _floorRing.SetPropertyBlock(_mpb);
            }
        }
    }
}
