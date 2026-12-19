using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Effects for crashes: sparks, flying bits, the smoke a damaged engine pours out, a burst hydrant's water jet and
    /// the crunch / clang of metal. Built in code (no assets) and shared by every car and piece of street furniture.
    /// </summary>
    public static class CityCrashFX
    {
        static ParticleSystem _sparks, _debris;
        static Material _sparkMat, _debrisMat, _smokeMat, _waterMat;
        static Transform _root;
        static AudioClip _crunch, _clang, _thump, _hiss, _shatter, _scrape;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _sparks = _debris = null;
            _sparkMat = _debrisMat = _smokeMat = _waterMat = null;
            _root = null;
            _crunch = _clang = _thump = _hiss = _shatter = _scrape = null;
        }

        // ================================================================== one-shots

        /// <summary>A shower of sparks at <paramref name="at"/>, thrown along <paramref name="dir"/>.</summary>
        public static void Sparks(Vector3 at, Vector3 dir, int count = 24)
        {
            if (!Ensure()) return;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
            dir.Normalize();
            for (int i = 0; i < count; i++)
            {
                var v = (dir * Random.Range(2f, 7f) + Random.insideUnitSphere * 4f + Vector3.up * Random.Range(1f, 4f));
                _sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.08f,
                    velocity = v,
                    startSize = Random.Range(0.025f, 0.05f),
                    startLifetime = Random.Range(0.25f, 0.7f),
                    startColor = Color.Lerp(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.92f, 0.6f), Random.value),
                }, 1);
            }
        }

        /// <summary>Bits of plastic, glass and metal knocked off at <paramref name="at"/> (moving with <paramref name="vel"/>).</summary>
        public static void Debris(Vector3 at, Vector3 vel, int count, Color tint)
        {
            if (!Ensure()) return;
            for (int i = 0; i < count; i++)
            {
                var c = Color.Lerp(tint, new Color(0.08f, 0.08f, 0.09f), Random.value * 0.6f);
                if (Random.value < 0.25f) c = new Color(0.65f, 0.75f, 0.8f, 0.9f);   // glass
                _debris.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.25f,
                    velocity = vel * Random.Range(0.3f, 0.8f) + Random.insideUnitSphere * 3f + Vector3.up * Random.Range(1f, 3.5f),
                    startSize = Random.Range(0.04f, 0.12f),
                    startLifetime = Random.Range(0.8f, 1.6f),
                    rotation = Random.Range(0f, 360f),
                    angularVelocity = Random.Range(-720f, 720f),
                    startColor = c,
                }, 1);
            }
        }

        /// <summary>A car's windows bursting (a rollover): a spray of pale glass and the crash of it going.</summary>
        public static void Glass(Vector3 at, Vector3 vel)
        {
            if (Ensure())
                for (int i = 0; i < 46; i++)
                {
                    _debris.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + Random.insideUnitSphere * 0.45f,
                        velocity = vel * Random.Range(0.4f, 0.9f) + Random.insideUnitSphere * 3.5f + Vector3.up * Random.Range(0.5f, 3f),
                        startSize = Random.Range(0.025f, 0.07f),
                        startLifetime = Random.Range(0.9f, 2f),
                        rotation = Random.Range(0f, 360f),
                        angularVelocity = Random.Range(-900f, 900f),
                        startColor = Color.Lerp(new Color(0.72f, 0.82f, 0.86f, 0.95f), new Color(0.9f, 0.95f, 1f, 0.8f), Random.value),
                    }, 1);
                }
            Sound(3, at, 1f);
        }

        /// <summary>Metal grinding on tarmac (a car sliding on its roof or side), looped by the car itself.</summary>
        public static AudioClip ScrapeLoop => _scrape != null ? _scrape : (_scrape = MakeScrape());

        /// <summary>Plays a crash sound: 0 = car crunch, 1 = metal pole clang, 2 = a light thump, 3 = glass shattering.</summary>
        public static void Sound(int kind, Vector3 at, float strength)
        {
            var clip = kind == 0 ? Crunch : kind == 1 ? Clang : kind == 3 ? Shatter : Thump;
            if (clip == null) return;
            float vol = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(strength)) * GameHUD.HUDAudio.Volume;
            if (vol <= 0.001f) return;
            AudioSource.PlayClipAtPoint(clip, at, vol);
        }

        // ================================================================== looping effects

        /// <summary>The smoke an engine pours out (a child of <paramref name="parent"/> at <paramref name="localPos"/>). Rate 0 = off.</summary>
        public static ParticleSystem MakeSmoke(Transform parent, Vector3 localPos)
        {
            if (!Ensure()) return null;
            var go = new GameObject("Engine Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // the cone points up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // trails behind a moving car
            main.maxParticles = 220;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.06f;
            main.startColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.25f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.6f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _smokeMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 10f;
            ps.Play();
            return ps;
        }

        /// <summary>A burst fire hydrant: a jet of water straight up for <paramref name="seconds"/>.</summary>
        public static void WaterJet(Vector3 at, float seconds)
        {
            if (!Ensure()) return;
            var go = new GameObject("Hydrant Jet");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.gravityModifier = 1f;
            main.startColor = new Color(0.75f, 0.85f, 0.95f, 0.55f);
            var em = ps.emission;
            em.rateOverTime = 160f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.06f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _waterMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            if (Hiss != null)
            {
                var a = go.AddComponent<AudioSource>();
                a.clip = Hiss;
                a.loop = true;
                a.spatialBlend = 1f;
                a.minDistance = 3f;
                a.maxDistance = 45f;
                a.volume = 0.5f * GameHUD.HUDAudio.Volume;
                a.Play();
            }
            go.AddComponent<FadeOut>().Begin(seconds, ps);
        }

        /// <summary>Stops a looping effect after a while, lets the last particles land, then removes it.</summary>
        sealed class FadeOut : MonoBehaviour
        {
            float _t, _stopAt;
            ParticleSystem _ps;
            AudioSource _a;
            public void Begin(float seconds, ParticleSystem ps) { _stopAt = seconds; _ps = ps; _a = GetComponent<AudioSource>(); }
            void Update()
            {
                _t += Time.deltaTime;
                if (_a != null && _t > _stopAt - 1.5f) _a.volume = Mathf.MoveTowards(_a.volume, 0f, Time.deltaTime * 0.4f);
                if (_t >= _stopAt && _ps != null && _ps.isEmitting) _ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (_t >= _stopAt + 2.5f) Destroy(gameObject);
            }
        }

        // ================================================================== setup

        /// <summary>The shared soft smoke material (for engine smoke).</summary>
        public static Material SmokeMaterial { get { Ensure(); return _smokeMat; } }

        static bool Ensure()
        {
            if (_root != null && _sparks != null) return true;
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return false;
            var rootGo = new GameObject("Crash FX");
            _root = rootGo.transform;

            _sparkMat = new Material(unlit) { name = "Sparks", hideFlags = HideFlags.DontSave };
            _sparkMat.SetTexture("_BaseMap", Dot(32, 3f));
            _sparkMat.SetColor("_BaseColor", new Color(3f, 2.2f, 1.2f, 1f));
            CityMaterialLibrary.Transparent(_sparkMat, true, true);
            _debrisMat = new Material(unlit) { name = "Debris", hideFlags = HideFlags.DontSave };
            _debrisMat.SetTexture("_BaseMap", Chip(32));
            _debrisMat.SetColor("_BaseColor", Color.white);
            CityMaterialLibrary.Transparent(_debrisMat, false, true);
            _smokeMat = new Material(unlit) { name = "Engine Smoke", hideFlags = HideFlags.DontSave };
            _smokeMat.SetTexture("_BaseMap", Puff(64));
            _smokeMat.SetColor("_BaseColor", Color.white);
            CityMaterialLibrary.Transparent(_smokeMat, false, true);
            _waterMat = new Material(unlit) { name = "Hydrant Water", hideFlags = HideFlags.DontSave };
            _waterMat.SetTexture("_BaseMap", Dot(32, 1.4f));
            _waterMat.SetColor("_BaseColor", Color.white);
            CityMaterialLibrary.Transparent(_waterMat, false, true);

            _sparks = MakeBurst("Sparks", _sparkMat, 600, 1f, true);
            _debris = MakeBurst("Debris", _debrisMat, 400, 1.6f, false);
            return true;
        }

        static ParticleSystem MakeBurst(string name, Material mat, int max, float gravity, bool stretch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.bounce = stretch ? 0.3f : 0.15f;
            col.dampen = 0.5f;
            col.lifetimeLoss = stretch ? 0.4f : 0f;
            col.quality = ParticleSystemCollisionQuality.Low;
            col.collidesWith = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f;
                r.lengthScale = 1.5f;
            }
            ps.Play();
            return ps;
        }

        static Texture2D Dot(int size, float power)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Dot", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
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

        /// <summary>A jagged little shard.</summary>
        static Texture2D Chip(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Chip", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float edge = 0.7f + 0.22f * Mathf.Sin(ang * 3f + 0.7f) + 0.1f * Mathf.Sin(ang * 7f);
                    float d = Mathf.Sqrt(u * u + v * v);
                    byte a = (byte)(d < edge ? 255 : 0);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>A soft, lumpy puff of smoke.</summary>
        static Texture2D Puff(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Puff", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.13f + 3.1f, y * 0.13f + 7.7f) * 0.55f + Mathf.PerlinNoise(x * 0.31f, y * 0.31f) * 0.45f;
                    float a = Mathf.Clamp01(1f - d) * Mathf.Lerp(0.45f, 1f, n);
                    a = Mathf.SmoothStep(0f, 1f, a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 200f));
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ================================================================== sounds

        static AudioClip Crunch => _crunch != null ? _crunch : (_crunch = MakeHit(0));
        static AudioClip Clang => _clang != null ? _clang : (_clang = MakeHit(1));
        static AudioClip Thump => _thump != null ? _thump : (_thump = MakeHit(2));
        static AudioClip Hiss => _hiss != null ? _hiss : (_hiss = MakeHiss());
        static AudioClip Shatter => _shatter != null ? _shatter : (_shatter = MakeShatter());

        /// <summary>A pane bursting: a bright crack, then a tinkling shower of pieces landing.</summary>
        static AudioClip MakeShatter()
        {
            const int rate = 44100;
            int n = (int)(rate * 1.3f);
            var data = new float[n];
            var rng = new System.Random(977);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                hp = 0.82f * (hp + noise - prev);   // high-passed: glassy hiss, no thud
                prev = noise;
                data[i] = hp * Mathf.Exp(-t * 16f) * 0.9f + hp * Mathf.Exp(-t * 3.5f) * 0.12f;
            }
            // The tinkles: short high pings scattered over the first second, thinning out.
            int ping = (int)(rate * 0.09f);
            for (int k = 0; k < 70; k++)
            {
                float u = (float)rng.NextDouble();
                int start = (int)((0.02f + u * u * 1.05f) * rate);
                float f = 2600f + (float)rng.NextDouble() * 5200f, a = 0.12f + (float)rng.NextDouble() * 0.2f;
                for (int j = 0; j < ping && start + j < n; j++)
                {
                    float d = j / (float)rate;
                    data[start + j] += Mathf.Sin(2f * Mathf.PI * f * d) * Mathf.Exp(-d * 55f) * a;
                }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] * Mathf.Clamp01((n - i) / (rate * 0.03f)), -1f, 1f);
            var clip = AudioClip.Create("Glass Shatter", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        /// <summary>A seamless second of metal grinding on tarmac: rough low noise with a rasping buzz.</summary>
        static AudioClip MakeScrape()
        {
            const int rate = 22050;
            int n = rate;
            var data = new float[n];
            var rng = new System.Random(4242);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, noise, 0.35f);
                lp2 = Mathf.Lerp(lp2, noise, 0.06f);
                // A raspy buzz (whole cycles per second, so the loop is seamless) that the noise rides on.
                float buzz = Mathf.Sin(2f * Mathf.PI * 93f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 187f * t);
                float grit = lp * (0.55f + 0.45f * buzz) + lp2 * 0.9f;
                // Uneven contact: slow wobble in loudness (2 and 3 Hz, whole cycles).
                float wob = 0.75f + 0.15f * Mathf.Sin(2f * Mathf.PI * 2f * t) + 0.1f * Mathf.Sin(2f * Mathf.PI * 3f * t + 1f);
                data[i] = Mathf.Clamp(grit * wob * 0.8f, -1f, 1f);
            }
            var clip = AudioClip.Create("Metal Scrape", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        /// <summary>0: crumpling sheet metal and breaking glass; 1: a hollow steel pole ringing; 2: a dull thump.</summary>
        static AudioClip MakeHit(int kind)
        {
            const int rate = 44100;
            float len = kind == 0 ? 0.9f : kind == 1 ? 1.4f : 0.35f;
            int n = (int)(rate * len);
            var data = new float[n];
            var rng = new System.Random(311 + kind * 17);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, noise, 0.25f);
                lp2 = Mathf.Lerp(lp2, noise, 0.04f);
                float s;
                if (kind == 0)
                {
                    float body = Mathf.Sin(2f * Mathf.PI * (60f - t * 25f) * t) * Mathf.Exp(-t * 9f) * 0.9f;
                    float crumple = lp * Mathf.Exp(-t * 6f) * (0.6f + 0.4f * Mathf.Sin(t * 90f));
                    float glass = t > 0.05f ? noise * Mathf.Exp(-(t - 0.05f) * 11f) * 0.35f * (rng.NextDouble() < 0.08 ? 1f : 0.25f) : 0f;
                    s = body + crumple + glass + lp2 * Mathf.Exp(-t * 4f) * 0.8f;
                }
                else if (kind == 1)
                {
                    float hit = lp * Mathf.Exp(-t * 40f) * 0.9f;
                    float ring = (Mathf.Sin(2f * Mathf.PI * 523f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1187f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 2311f * t) * 0.15f)
                                 * Mathf.Exp(-t * 3.2f) * 0.45f;
                    float thud = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 12f) * 0.8f;
                    s = hit + ring + thud;
                }
                else
                {
                    s = Mathf.Sin(2f * Mathf.PI * (110f - t * 120f) * t) * Mathf.Exp(-t * 18f) + lp2 * Mathf.Exp(-t * 20f) * 1.4f;
                }
                data[i] = Mathf.Clamp(s * Mathf.Clamp01((n - i) / (rate * 0.02f)), -1f, 1f);
            }
            var clip = AudioClip.Create(kind == 0 ? "Car Crunch" : kind == 1 ? "Pole Clang" : "Thump", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        static AudioClip MakeHiss()
        {
            const int rate = 22050;
            int n = rate;
            var data = new float[n];
            var rng = new System.Random(5);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, noise, 0.6f);
                data[i] = (noise - lp) * 0.5f;
            }
            var clip = AudioClip.Create("Water Hiss", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }
}
