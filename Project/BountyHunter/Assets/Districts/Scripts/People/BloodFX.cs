using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts
{
    /// <summary>
    /// Blood: sprays of droplets and mist where someone is shot or hit by a car, wet splats where it lands, and a
    /// pool that spreads under a body. Everything is pooled (one particle system each for droplets and mist, a
    /// ring of splat quads), lives only on this machine and is never saved.
    /// </summary>
    public static class BloodFX
    {
        const int MaxSplats = 240, MaxPools = 16;
        static ParticleSystem _drops, _mist;
        static Material _dropMat, _mistMat, _splatMat, _poolMat;
        static Mesh _quad;
        static Transform _root;
        static readonly List<Splat> Splats = new List<Splat>();
        static readonly List<GrowingPool> Pools = new List<GrowingPool>();
        static int _next, _nextPool;
        static BloodRunner _runner;

        sealed class Splat
        {
            public Transform t;
            public MeshRenderer r;
            public float delay, grow, size, age;
            public Vector2 stretch = Vector2.one;
            public bool active;
        }

        // Unlit drops: bright enough to read as red at night (they're small and fast).
        static readonly Color Dark = new Color(0.26f, 0.008f, 0.01f), Bright = new Color(0.6f, 0.025f, 0.03f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _drops = _mist = null;
            _dropMat = _mistMat = _splatMat = _poolMat = null;
            _quad = null;
            _root = null;
            Splats.Clear();
            Pools.Clear();
            _next = _nextPool = 0;
            _runner = null;
        }

        /// <summary>Surfaces blood lands on and splats stick to (not people, bodies or triggers).</summary>
        public static int GroundMask => Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian) & ~(1 << CityLayers.Corpse);

        // ================================================================== public

        /// <summary>A gunshot wound: a jet of droplets out along <paramref name="dir"/> (and a little back-spatter), mist, splats below.</summary>
        public static void Spray(Vector3 point, Vector3 dir, float strength = 1f)
        {
            if (!Application.isPlaying) return;
            Ensure();
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            int n = Mathf.RoundToInt(Mathf.Lerp(18f, 46f, Mathf.Clamp01(strength)));
            for (int i = 0; i < n; i++)
            {
                bool back = i % 5 == 0;   // back-spatter towards the shooter
                var d = (back ? -dir * 0.6f : dir) + Random.insideUnitSphere * (back ? 0.6f : 0.42f) + Vector3.up * Random.Range(0.05f, 0.45f);
                EmitDrop(point, d.normalized * Random.Range(1.6f, 5.2f) * Mathf.Lerp(0.8f, 1.2f, strength), Random.Range(0.018f, 0.055f));
            }
            for (int i = 0; i < 3; i++) EmitMist(point + dir * 0.1f * i, dir * Random.Range(0.4f, 1.1f) + Random.insideUnitSphere * 0.3f, Random.Range(0.18f, 0.32f) * (0.8f + strength * 0.4f));
            // Where it lands: a couple of splats ahead of the wound and one under it.
            var flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Random.insideUnitCircle.normalized.X0Y();
            flat.Normalize();
            SplatAt(point + flat * Random.Range(0.6f, 1.6f), Random.Range(0.35f, 0.65f) * (0.7f + strength * 0.5f), Random.Range(0.18f, 0.35f));
            if (strength > 0.5f) SplatAt(point + flat * Random.Range(1.4f, 2.6f) + Random.insideUnitCircle.X0Y() * 0.4f, Random.Range(0.2f, 0.4f), Random.Range(0.3f, 0.5f));
            SplatAt(point + Random.insideUnitCircle.X0Y() * 0.3f, Random.Range(0.25f, 0.45f), 0.12f);
        }

        /// <summary>Someone hit by a car: a big burst thrown along with the body, a smeared trail of splats.</summary>
        public static void Impact(Vector3 point, Vector3 velocity, float strength = 1f)
        {
            if (!Application.isPlaying) return;
            Ensure();
            float speed = velocity.magnitude;
            var dir = speed > 0.01f ? velocity / speed : Vector3.forward;
            int n = Mathf.RoundToInt(Mathf.Lerp(30f, 80f, Mathf.Clamp01(strength)));
            for (int i = 0; i < n; i++)
            {
                var d = dir * Random.Range(0.3f, 1f) + Random.insideUnitSphere * 0.8f + Vector3.up * Random.Range(0.2f, 1f);
                EmitDrop(point + Random.insideUnitSphere * 0.25f, d.normalized * Random.Range(2f, 4f + speed * 0.45f), Random.Range(0.025f, 0.07f));
            }
            for (int i = 0; i < 5; i++) EmitMist(point + Random.insideUnitSphere * 0.3f, dir * speed * 0.25f + Random.insideUnitSphere, Random.Range(0.3f, 0.55f));
            var flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            flat.Normalize();
            int trail = 3 + Mathf.Min(5, Mathf.RoundToInt(speed * 0.25f));
            for (int i = 0; i < trail; i++)
                SplatAt(point + flat * (0.5f + i * Random.Range(0.8f, 1.4f) * Mathf.Max(1f, speed * 0.12f)) + Random.insideUnitCircle.X0Y() * 0.5f,
                    Random.Range(0.4f, 0.9f), 0.15f + i * 0.08f);
        }

        /// <summary>A puddle that spreads under a body over <paramref name="seconds"/>. Returns false if there's no ground there.</summary>
        public static bool Pool(Vector3 at, float size, float seconds = 9f) => SplatAt(at, size, 0f, seconds, true);

        /// <summary>
        /// One pulse of blood out of a wound (a heartbeat's spurt, or a slow ooze when <paramref name="speed"/> is
        /// low): <paramref name="count"/> drops along <paramref name="dir"/>, and a splat where most of it lands.
        /// </summary>
        public static void Spurt(Vector3 at, Vector3 dir, float speed, int count, float spread = 0.25f, bool splat = true)
        {
            if (!Application.isPlaying || count <= 0) return;
            Ensure();
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.down;
            for (int i = 0; i < count; i++)
            {
                var d = (dir + Random.insideUnitSphere * spread).normalized;
                EmitDrop(at + Random.insideUnitSphere * 0.015f, d * speed * Random.Range(0.7f, 1.15f), Random.Range(0.02f, 0.048f) * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(speed / 3f)));
            }
            if (speed > 1.6f && Random.value < 0.5f) EmitMist(at, dir * speed * 0.2f, Random.Range(0.08f, 0.16f));
            if (!splat) return;
            // Where the jet comes down: a short ballistic fall to the ground below.
            if (!Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var g, 4f, GroundMask, QueryTriggerInteraction.Ignore)) return;
            var v = dir * speed;
            float h = Mathf.Max(0f, at.y - g.point.y), vy = v.y, grav = 9.81f;
            float tf = (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * grav * h))) / grav;
            var land = at + new Vector3(v.x, 0f, v.z) * tf;
            SplatAt(land + Random.insideUnitCircle.X0Y() * 0.06f, Random.Range(0.1f, 0.2f) * Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp01(count / 14f)), tf, 0.1f);
        }

        /// <summary>A streak of blood on the ground where a bleeding body slid or was dragged, <paramref name="length"/> along <paramref name="along"/>.</summary>
        public static void Smear(Vector3 at, Vector3 along, float width, float length)
        {
            if (!Application.isPlaying) return;
            Ensure();
            along = Vector3.ProjectOnPlane(along, Vector3.up);
            if (along.sqrMagnitude < 0.0001f) along = Vector3.forward;
            var s = Place(at, width, 0f, 0.08f, false);
            if (s == null) return;
            var n = -s.t.forward;   // the quad faces back along its normal
            s.t.rotation = Quaternion.LookRotation(-n, Vector3.ProjectOnPlane(along, n).normalized);
            s.stretch = new Vector2(1f, Mathf.Max(1f, length / Mathf.Max(0.05f, width)));
        }

        /// <summary>A puddle you keep growing yourself (see <see cref="PoolHandle.Size"/>), e.g. under a body that keeps bleeding.</summary>
        public static PoolHandle StartPool(Vector3 near)
        {
            if (!Application.isPlaying) return null;
            Ensure();
            if (!Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, GroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.6f) return null;
            GrowingPool p;
            if (Pools.Count < MaxPools)
            {
                var go = new GameObject("Blood Pool") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.sharedMaterial = _poolMat;
                p = new GrowingPool { t = go.transform };
                Pools.Add(p);
            }
            else
            {
                p = Pools[_nextPool];
                _nextPool = (_nextPool + 1) % MaxPools;
                p.handle?.Detach();
            }
            p.t.gameObject.SetActive(true);
            p.t.position = hit.point + hit.normal * (0.017f + Random.Range(0f, 0.002f));
            p.t.rotation = Quaternion.LookRotation(-hit.normal, Random.insideUnitCircle.X0Y().normalized + Vector3.forward * 0.01f);
            p.t.localScale = Vector3.one * 0.001f;
            p.handle = new PoolHandle(p);
            return p.handle;
        }

        internal sealed class GrowingPool
        {
            public Transform t;
            public PoolHandle handle;
        }

        /// <summary>A pool from <see cref="StartPool"/>: set its size (metres across) as the blood runs out.</summary>
        public sealed class PoolHandle
        {
            GrowingPool _p;
            float _size;
            internal PoolHandle(GrowingPool p) => _p = p;
            internal void Detach() => _p = null;
            /// <summary>False once the pool has been reused for another body.</summary>
            public bool Alive => _p != null && _p.t != null;
            public float Size
            {
                get => _size;
                set
                {
                    _size = value;
                    if (Alive) _p.t.localScale = Vector3.one * Mathf.Max(0.001f, value);
                }
            }
        }

        static AudioClip _thud;

        /// <summary>The dull smack of a body hitting a car, heard from where it happened.</summary>
        public static void Thud(Vector3 at, float strength)
        {
            if (!Application.isPlaying) return;
            if (_thud == null)
            {
                const int rate = 44100;
                int n = (int)(rate * 0.42f);
                var data = new float[n];
                var rng = new System.Random(77);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    lp = Mathf.Lerp(lp, (float)rng.NextDouble() * 2f - 1f, 0.18f);
                    float body = Mathf.Sin(2f * Mathf.PI * (62f - t * 40f) * t) * Mathf.Exp(-t * 11f);
                    float crack = lp * Mathf.Exp(-t * 32f) * 0.8f;
                    float glass = Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 26f) * 0.06f;
                    data[i] = Mathf.Clamp((body * 0.9f + crack + glass) * Mathf.Clamp01((n - i) / (rate * 0.01f)), -1f, 1f);
                }
                _thud = AudioClip.Create("Body Thud", n, 1, rate, false);
                _thud.SetData(data, 0);
                _thud.hideFlags = HideFlags.DontSave;
            }
            AudioSource.PlayClipAtPoint(_thud, at, Mathf.Lerp(0.5f, 1f, strength) * GameHUD.HUDAudio.Volume);
        }

        // ================================================================== particles

        static void EmitDrop(Vector3 pos, Vector3 vel, float size)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = size,
                startLifetime = Random.Range(0.7f, 1.4f),
                startColor = Color.Lerp(Dark, Bright, Random.value),
                applyShapeToPosition = false,
            };
            _drops.Emit(p, 1);
        }

        static void EmitMist(Vector3 pos, Vector3 vel, float size)
        {
            var c = Color.Lerp(Dark, Bright, 0.6f);
            c.a = 0.55f;
            var p = new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startSize = size, startLifetime = Random.Range(0.25f, 0.45f), startColor = c,
                rotation = Random.Range(0f, 360f),
            };
            _mist.Emit(p, 1);
        }

        // ================================================================== splats

        static bool SplatAt(Vector3 near, float size, float delay, float grow = 0.12f, bool pool = false) => Place(near, size, delay, grow, pool) != null;

        static Splat Place(Vector3 near, float size, float delay, float grow, bool pool)
        {
            if (!Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, GroundMask, QueryTriggerInteraction.Ignore)) return null;
            if (hit.normal.y < 0.6f) return null;   // walls and car sides: the droplets show it
            var s = NextSplat();
            s.t.position = hit.point + hit.normal * (pool ? 0.016f : 0.012f + Random.Range(0f, 0.004f));
            s.t.rotation = Quaternion.LookRotation(-hit.normal, Random.insideUnitCircle.X0Y().normalized + Vector3.forward * 0.01f) ;
            s.t.Rotate(0f, 0f, Random.Range(0f, 360f), Space.Self);
            s.t.localScale = Vector3.one * 0.001f;
            s.r.sharedMaterial = pool ? _poolMat : _splatMat;
            s.size = size;
            s.stretch = Vector2.one;
            s.delay = delay;
            s.grow = Mathf.Max(0.05f, grow);
            s.age = 0f;
            s.active = true;
            s.t.gameObject.SetActive(true);
            return s;
        }

        static Splat NextSplat()
        {
            if (Splats.Count < MaxSplats)
            {
                var go = new GameObject("Blood Splat") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                var s = new Splat { t = go.transform, r = mr };
                Splats.Add(s);
                return s;
            }
            var old = Splats[_next];
            _next = (_next + 1) % MaxSplats;
            return old;
        }

        sealed class BloodRunner : MonoBehaviour
        {
            void Update()
            {
                float dt = Time.deltaTime;
                foreach (var s in Splats)
                {
                    if (!s.active || s.t == null) continue;
                    s.age += dt;
                    float k = Mathf.Clamp01((s.age - s.delay) / s.grow);
                    k = 1f - (1f - k) * (1f - k);   // ease out
                    float sz = Mathf.Max(0.001f, s.size * k);
                    s.t.localScale = new Vector3(sz * s.stretch.x, sz * s.stretch.y, 1f);
                    if (k >= 1f) s.active = false;
                }
            }
        }

        // ================================================================== setup

        static void Ensure()
        {
            if (_root != null && _drops != null) return;
            var rootGo = new GameObject("Blood FX") { hideFlags = HideFlags.DontSave };
            _root = rootGo.transform;
            _runner = rootGo.AddComponent<BloodRunner>();
            Splats.Clear();
            Pools.Clear();
            _next = _nextPool = 0;

            var unlitParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _dropMat = new Material(unlitParticles) { name = "Blood Drop", hideFlags = HideFlags.DontSave };
            _dropMat.SetTexture("_BaseMap", Dot(32, 2.2f));
            _dropMat.SetColor("_BaseColor", Color.white);
            CityMaterialLibrary.Transparent(_dropMat, false, true);
            _mistMat = new Material(unlitParticles) { name = "Blood Mist", hideFlags = HideFlags.DontSave };
            _mistMat.SetTexture("_BaseMap", Dot(64, 1.1f));
            _mistMat.SetColor("_BaseColor", Color.white);
            CityMaterialLibrary.Transparent(_mistMat, false, true);

            _drops = MakeSystem("Blood Drops", _dropMat, true);
            _mist = MakeSystem("Blood Mist", _mistMat, false);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _splatMat = new Material(lit) { name = "Blood Splat", hideFlags = HideFlags.DontSave };
            _splatMat.SetTexture("_BaseMap", SplatTexture(128, 7, false));
            _splatMat.SetColor("_BaseColor", new Color(0.36f, 0.014f, 0.016f, 0.96f));
            // A touch of glow so blood still reads red in the dark streets (pure black otherwise).
            _splatMat.EnableKeyword("_EMISSION");
            _splatMat.SetColor("_EmissionColor", new Color(0.05f, 0.002f, 0.002f));
            _splatMat.SetFloat("_Smoothness", 0.88f);
            _splatMat.SetFloat("_Metallic", 0f);
            CityMaterialLibrary.Transparent(_splatMat, false, false);
            _splatMat.renderQueue = (int)RenderQueue.Transparent - 60;
            _poolMat = new Material(_splatMat) { name = "Blood Pool", hideFlags = HideFlags.DontSave };
            _poolMat.SetTexture("_BaseMap", SplatTexture(128, 31, true));
            _poolMat.SetColor("_BaseColor", new Color(0.28f, 0.009f, 0.011f, 0.97f));
            _poolMat.SetColor("_EmissionColor", new Color(0.04f, 0.0015f, 0.0015f));
            _poolMat.SetFloat("_Smoothness", 0.93f);
            _poolMat.renderQueue = (int)RenderQueue.Transparent - 61;

            _quad = new Mesh { name = "Blood Quad", hideFlags = HideFlags.DontSave };
            _quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            _quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            _quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            _quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            _quad.RecalculateTangents();
            _quad.RecalculateBounds();
        }

        static ParticleSystem MakeSystem(string name, Material mat, bool drops)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = drops ? 2500 : 300;
            main.gravityModifier = drops ? 1f : 0.05f;
            main.startSpeed = 0f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (drops)
            {
                var col = ps.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.lifetimeLoss = 1f;       // a drop that lands is gone (a splat shows it)
                col.bounce = 0f;
                col.dampen = 1f;
                col.quality = ParticleSystemCollisionQuality.Medium;
                col.collidesWith = GroundMask;
                col.radiusScale = 0.5f;
            }
            else
            {
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var color = ps.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                color.color = g;
                var vel = ps.limitVelocityOverLifetime;
                vel.enabled = true;
                vel.limit = 0.5f;
                vel.dampen = 0.3f;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (drops)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.035f;
                r.lengthScale = 1.4f;
            }
            ps.Play();
            return ps;
        }

        // ================================================================== textures

        /// <summary>A soft round dot (falloff sharpness <paramref name="power"/>).</summary>
        static Texture2D Dot(int size, float power)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Blood Dot", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 1f / power);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * 1.3f) * 255f));
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        static float Noise(float u, float v, int seed)
        {
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx), Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx), fy);
        }

        /// <summary>
        /// A splat: a lumpy blob with ragged edges and satellite droplets (or, for a pool, a smoother, rounder puddle).
        /// Alpha = coverage; RGB darkens towards the thick middle.
        /// </summary>
        static Texture2D SplatTexture(int size, int seed, bool pool)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = pool ? "Blood Pool" : "Blood Splat", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            var rng = new System.Random(seed);
            var drops = new List<Vector3>();
            if (!pool)
                for (int i = 0; i < 14; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 0.45f + (float)rng.NextDouble() * 0.45f;
                    drops.Add(new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.02f + (float)rng.NextDouble() * 0.05f));
                }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                float lumpy = pool
                    ? 0.62f + 0.12f * Noise(Mathf.Cos(ang) * 2f + 5f, Mathf.Sin(ang) * 2f + 5f, seed)
                    : 0.38f + 0.22f * Noise(Mathf.Cos(ang) * 3f + 9f, Mathf.Sin(ang) * 3f + 9f, seed) + 0.08f * Noise(u * 9f + 3f, v * 9f + 3f, seed + 4);
                float a = Mathf.Clamp01((lumpy - r) * (pool ? 18f : 26f));
                foreach (var dp in drops)
                {
                    float dd = Mathf.Sqrt((u - dp.x) * (u - dp.x) + (v - dp.y) * (v - dp.y));
                    a = Mathf.Max(a, Mathf.Clamp01((dp.z - dd) * 60f));
                }
                float thick = Mathf.Clamp01(1f - r / Mathf.Max(0.2f, lumpy));
                byte c = (byte)(255f * Mathf.Lerp(1f, 0.55f, thick));
                px[y * size + x] = new Color32(c, c, c, (byte)(a * 255f));
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static Vector3 X0Y(this Vector2 v) => new Vector3(v.x, 0f, v.y);
    }
}
