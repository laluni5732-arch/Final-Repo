using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Devices
{
    /// <summary>
    /// The holo armband as a 3D object: a dark band round the forearm just behind the wrist, glowing rims, a curved
    /// display module on the back of the wrist and the projector lens the hologram comes out of. Built in code
    /// (no art needed). Local space: Z along the forearm towards the hand, Y out of the display (back of the hand).
    /// </summary>
    public sealed class ArmbandModel
    {
        /// <summary>Tint of the glow, screen and the hologram it projects.</summary>
        public static Color GlowColor = new Color(0.25f, 0.88f, 1f);

        public readonly Transform Root;
        /// <summary>The projector lens (the hologram's beam starts here).</summary>
        public readonly Transform Emitter;
        readonly Renderer _renderer;
        readonly Material _glow, _screen;
        float _radius;
        float _activity = -1f;
        bool _visible = true;

        static readonly Dictionary<int, (Mesh mesh, int[] slots)> Meshes = new Dictionary<int, (Mesh, int[])>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Meshes.Clear();

        /// <summary>Band width along the arm (metres, at real size).</summary>
        public const float Width = 0.054f;

        ArmbandModel(Transform parent, int layer, float radius, bool shadows, string name)
        {
            _radius = Mathf.Clamp(radius, 0.018f, 0.08f);
            var go = new GameObject(name) { layer = layer };
            Root = go.transform;
            Root.SetParent(parent, false);

            // Mesh per radius (quantised to millimetres so the FP / TP bands share where they can).
            int key = Mathf.RoundToInt(_radius * 1000f);
            _radius = key / 1000f;
            if (!Meshes.TryGetValue(key, out var built) || built.mesh == null)
            {
                built.mesh = Build(key / 1000f, out built.slots);
                Meshes[key] = built;
            }
            go.AddComponent<MeshFilter>().sharedMesh = built.mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            _renderer.receiveShadows = shadows;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            var c = GlowColor;
            _glow = ItemPickup.MakeMat(c * 0.35f, c * 2.6f, 0.6f, 0f);
            _screen = ItemPickup.MakeMat(new Color(0.01f, 0.014f, 0.02f), c * 0.6f, 0.94f, 0f);
            var shell = ItemPickup.MakeMat(new Color(0.045f, 0.05f, 0.058f), Color.black, 0.42f, 0.25f);
            var metal = ItemPickup.MakeMat(new Color(0.16f, 0.17f, 0.19f), Color.black, 0.7f, 0.9f);
            var rubber = ItemPickup.MakeMat(new Color(0.02f, 0.021f, 0.024f), Color.black, 0.15f, 0f);
            var mats = new Material[built.slots.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                switch ((ItemSlot)built.slots[i])
                {
                    case ItemSlot.Glow: mats[i] = _glow; break;
                    case ItemSlot.Screen: mats[i] = _screen; break;
                    case ItemSlot.Metal: mats[i] = metal; break;
                    case ItemSlot.Rubber: mats[i] = rubber; break;
                    default: mats[i] = shell; break;
                }
            }
            _renderer.sharedMaterials = mats;

            var e = new GameObject("Emitter") { layer = layer };
            Emitter = e.transform;
            Emitter.SetParent(Root, false);
            Emitter.localPosition = EmitterLocal(_radius);
        }

        static Vector3 EmitterLocal(float r) => new Vector3(0f, r + 0.018f, 0.019f);   // band surface (r + 4.5 mm) + 13.5 mm

        /// <summary>A band for a forearm of <paramref name="radius"/> (metres) under <paramref name="parent"/>.</summary>
        public static ArmbandModel Create(Transform parent, int layer, float radius, bool castShadows, string name = "Holo Armband") =>
            new ArmbandModel(parent, layer, radius, castShadows, name);

        /// <summary>
        /// Puts the band on a forearm: <paramref name="along"/> of the way from the elbow to the wrist, its display on
        /// the side the back of the hand faces.
        /// </summary>
        public void Place(Vector3 elbow, Vector3 wrist, Vector3 backOfHand, float along = 0.82f)
        {
            var axis = wrist - elbow;
            if (axis.sqrMagnitude < 1e-8f) return;
            var up = Vector3.ProjectOnPlane(backOfHand, axis);
            if (up.sqrMagnitude < 1e-8f) up = Vector3.ProjectOnPlane(Vector3.up, axis);
            Root.SetPositionAndRotation(Vector3.Lerp(elbow, wrist, along), Quaternion.LookRotation(axis, up));
        }

        public void SetVisible(bool on)
        {
            if (on == _visible || _renderer == null) return;
            _visible = on;
            _renderer.enabled = on;
        }

        /// <summary>0 = idle (soft glow), 1 = projecting the hologram (bright, flickering a little).</summary>
        public void SetActivity(float a)
        {
            a = Mathf.Clamp01(a);
            float flicker = a > 0.01f ? 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 47f) * Mathf.Sin(Time.unscaledTime * 13f) : 1f;
            float k = Mathf.Lerp(1f, 2.4f, a) * flicker;
            if (Mathf.Abs(k - _activity) < 0.005f) return;
            _activity = k;
            var c = GlowColor;
            if (_glow != null) _glow.SetColor(EmissionId, c * 2.6f * k);
            if (_screen != null) _screen.SetColor(EmissionId, c * Mathf.Lerp(0.6f, 1.6f, a));
        }

        public void Destroy()
        {
            // Every material on the band is its own (the meshes are shared and cached).
            if (_renderer != null)
                foreach (var m in _renderer.sharedMaterials)
                    if (m != null) Object.Destroy(m);
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        // ================================================================== mesh

        static Mesh Build(float r, out int[] slots)
        {
            var b = new ItemMeshBuilder();
            const int Shell = (int)ItemSlot.Polymer, Metal = (int)ItemSlot.Metal, Glow = (int)ItemSlot.Glow,
                      Screen = (int)ItemSlot.Screen, Rubber = (int)ItemSlot.Rubber;
            float w = Width, half = w * 0.5f;
            float R = r + 0.0045f;   // band surface

            // The band: an open sleeve (the arm fills the inside), rolled metal rims and two thin light lines.
            b.Cyl(Shell, new Vector3(0f, 0f, -half + 0.004f), new Vector3(0f, 0f, half - 0.004f), R, 32, false, false);
            b.Cyl(Rubber, new Vector3(0f, 0f, -half), new Vector3(0f, 0f, -half + 0.004f), R - 0.0015f, 32, false, false, 0f, R);
            b.Cyl(Rubber, new Vector3(0f, 0f, half - 0.004f), new Vector3(0f, 0f, half), R, 32, false, false, 0f, R - 0.0015f);
            b.Torus(Metal, new Vector3(0f, 0f, -half + 0.004f), Vector3.forward, R + 0.0006f, 0.0022f, 40, 8);
            b.Torus(Metal, new Vector3(0f, 0f, half - 0.004f), Vector3.forward, R + 0.0006f, 0.0022f, 40, 8);
            b.Torus(Glow, new Vector3(0f, 0f, -half + 0.0115f), Vector3.forward, R + 0.0002f, 0.0009f, 40, 6);
            b.Torus(Glow, new Vector3(0f, 0f, half - 0.0115f), Vector3.forward, R + 0.0002f, 0.0009f, 40, 6);
            // Segment seams round the band (armoured plates, not cloth).
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f + 18f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 40f) continue;   // not under the display
                var rot = Quaternion.AngleAxis(a, Vector3.forward);
                b.Box(Metal, rot * new Vector3(R + 0.0003f, 0f, 0f), new Vector3(0.0012f, 0.0014f, w * 0.7f), 0f, rot);
            }

            // Display module on the back of the wrist: a housing sunk into the band, a cap, the screen, light strips
            // and the projector lens at the hand end.
            float top = R;
            b.Box(Metal, new Vector3(0f, top - 0.003f, 0f), new Vector3(0.036f, 0.024f, 0.05f), 0.0025f);
            b.Box(Shell, new Vector3(0f, top + 0.0105f, -0.004f), new Vector3(0.034f, 0.003f, 0.036f), 0.001f);
            b.Box(Screen, new Vector3(0f, top + 0.0124f, -0.0055f), new Vector3(0.027f, 0.0008f, 0.027f));
            b.Box(Glow, new Vector3(0f, top + 0.0123f, 0.0105f), new Vector3(0.024f, 0.0008f, 0.0014f));
            b.Box(Glow, new Vector3(-0.009f, top + 0.0123f, -0.0207f), new Vector3(0.0045f, 0.0008f, 0.0012f));
            b.Box(Glow, new Vector3(-0.0025f, top + 0.0123f, -0.0207f), new Vector3(0.0045f, 0.0008f, 0.0012f));
            var lens = EmitterLocal(r);
            b.Cyl(Metal, new Vector3(0f, top + 0.008f, lens.z), new Vector3(0f, top + 0.0125f, lens.z), 0.0058f, 20, false, true, 0.0008f);
            b.Torus(Glow, new Vector3(0f, top + 0.0127f, lens.z), Vector3.up, 0.0045f, 0.0008f, 24, 6);
            b.Cyl(Glow, new Vector3(0f, top + 0.0119f, lens.z), new Vector3(0f, top + 0.0131f, lens.z), 0.0031f, 18, false, true);
            // Side buttons.
            b.Box(Metal, new Vector3(R + 0.0012f, 0.006f, 0.007f), new Vector3(0.003f, 0.004f, 0.008f), 0.0008f);
            b.Box(Metal, new Vector3(R + 0.0012f, 0.006f, -0.007f), new Vector3(0.003f, 0.004f, 0.008f), 0.0008f);
            return b.ToMesh("Holo Armband " + Mathf.RoundToInt(r * 1000f) + "mm", out slots);
        }

        // ================================================================== fitting

        /// <summary>
        /// How thick the arm is where the band goes: the radius (metres) that 90% of the arm mesh's vertices around
        /// that part of the forearm sit inside. -1 if it can't tell. The arms must be posed.
        /// </summary>
        public static float MeasureForearm(IReadOnlyList<Renderer> renderers, Vector3 elbow, Vector3 wrist, float along)
        {
            if (renderers == null) return -1f;
            var axis = wrist - elbow;
            float len = axis.magnitude;
            if (len < 1e-4f) return -1f;
            axis /= len;
            var radii = new List<float>(256);
            var baked = new Mesh { hideFlags = HideFlags.DontSave };
            var verts = new List<Vector3>(4096);
            try
            {
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    Matrix4x4 m;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        if (smr.sharedMesh == null) continue;
                        smr.BakeMesh(baked, true);
                        baked.GetVertices(verts);
                        m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    }
                    else
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                        mf.sharedMesh.GetVertices(verts);
                        m = r.transform.localToWorldMatrix;
                    }
                    foreach (var v in verts)
                    {
                        var p = m.MultiplyPoint3x4(v) - elbow;
                        float s = Vector3.Dot(p, axis) / len;
                        if (s < along - 0.1f || s > along + 0.05f) continue;
                        float d = (p - axis * (s * len)).magnitude;
                        if (d < len * 0.45f) radii.Add(d);
                    }
                }
            }
            finally { Object.Destroy(baked); }
            if (radii.Count < 8) return -1f;
            radii.Sort();
            return radii[Mathf.Clamp((int)(radii.Count * 0.9f), 0, radii.Count - 1)];
        }
    }
}
