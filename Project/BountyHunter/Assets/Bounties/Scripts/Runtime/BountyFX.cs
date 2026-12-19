using System;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>Kinds of effect a bounty can produce (co-op mirrors them, see <see cref="BountyFX.Emitted"/>).</summary>
    public enum FxKind : byte { Shockwave = 1, Flash = 2, Shake = 3, Sound = 4, Bubble = 5, Projectile = 6 }

    /// <summary>
    /// One effect a bounty produced, as data. Fields per kind:
    /// Shockwave: position, color, a = radius, b = duration.
    /// Flash: position, color, a = intensity, b = range, c = duration.
    /// Shake: position = source, a = amplitude, b = duration, c = falloff distance.
    /// Sound: clip, position, a = volume, b = pitch.
    /// Bubble: position = offset from the bounty, color, a = radius, b = duration.
    /// Projectile: position, vector = velocity, color, a = damage, b = gravity, c = puddle radius, d = puddle damage/s, e = puddle duration.
    /// </summary>
    public struct FxEvent
    {
        public FxKind kind;
        public byte clip;
        public Vector3 position, vector;
        public Color color;
        public float a, b, c, d, e;
    }

    /// <summary>
    /// Effects used by bounty abilities, all built in code: shockwave rings, light flashes, camera shake,
    /// synthesised sounds, projectiles, burning puddles and shield bubbles.
    /// </summary>
    public static class BountyFX
    {
        static Material _additive;
        static Mesh _ring, _disc;
        static MaterialPropertyBlock _mpb;

        // ------------------------------------------------------------------ co-op mirroring

        /// <summary>
        /// The bounty whose AI or ability is running right now (set by <see cref="BountyTarget"/> around its own code).
        /// Effects made while it is set are reported through <see cref="Emitted"/>.
        /// </summary>
        public static BountyTarget Source { get; internal set; }

        /// <summary>
        /// Co-op: a bounty this game simulates produced an effect. The other players replay it on their copy of
        /// the bounty with <see cref="Replay"/> (projectiles included: each game checks hits on its own player).
        /// </summary>
        public static event Action<BountyTarget, FxEvent> Emitted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Source = null; Emitted = null; }

        static void Emit(FxEvent e)
        {
            var s = Source;
            if (s != null && !s.IsRemote) Emitted?.Invoke(s, e);
        }

        internal static void EmitFrom(BountyTarget source, FxEvent e)
        {
            if (source != null && !source.IsRemote) Emitted?.Invoke(source, e);
        }

        /// <summary>Co-op: plays an effect another player's game produced, on <paramref name="copy"/> (our copy of that bounty, may be null).</summary>
        public static void Replay(BountyTarget copy, FxEvent e)
        {
            var prev = Source;
            Source = null;   // never echo a replay back
            try
            {
                switch (e.kind)
                {
                    case FxKind.Shockwave: Shockwave(e.position, e.a, e.color, e.b); break;
                    case FxKind.Flash: Flash(e.position, e.color, e.a, e.b, e.c); break;
                    case FxKind.Shake: Shake(e.a, e.b, e.position, e.c); break;
                    case FxKind.Sound: Sound(ClipById(e.clip), e.position, e.a, e.b); break;
                    case FxKind.Bubble:
                        if (copy != null) Bubble(copy.transform, e.position, e.a, e.color, e.b);
                        break;
                    case FxKind.Projectile:
                    {
                        var p = BountyProjectile.Launch(e.position, e.vector, copy != null ? copy.transform : null, e.color);
                        p.damage = e.a;
                        p.gravity = e.b;
                        p.puddleRadius = e.c;
                        p.puddleDamagePerSecond = e.d;
                        p.puddleDuration = e.e;
                        break;
                    }
                }
            }
            finally { Source = prev; }
        }

        static byte ClipId(AudioClip clip)
        {
            if (clip == null) return 0;
            if (clip == _roar) return 1;
            if (clip == _boom) return 2;
            if (clip == _spit) return 3;
            if (clip == _splat) return 4;
            if (clip == _whoosh) return 5;
            if (clip == _thud) return 6;
            return 0;
        }

        static AudioClip ClipById(byte id) => id switch
        {
            1 => Roar,
            2 => Boom,
            3 => Spit,
            4 => Splat,
            5 => Whoosh,
            6 => Thud,
            _ => null,
        };

        /// <summary>Unlit transparent material; colour (HDR) set per renderer.</summary>
        internal static Material Transparent
        {
            get
            {
                if (_additive == null)
                {
                    _additive = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, name = "BountyFX" };
                    _additive.renderQueue = 3100;
                }
                return _additive;
            }
        }

        /// <summary>RGB times <paramref name="intensity"/> (HDR, for bloom) with a separate alpha.</summary>
        public static Color Hdr(Color c, float intensity, float alpha) => new Color(c.r * intensity, c.g * intensity, c.b * intensity, Mathf.Clamp01(alpha));

        internal static void SetColor(Renderer r, Color c)
        {
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetColor("_Color", c);
            r.SetPropertyBlock(_mpb);
        }

        static Mesh RingMesh => _ring != null ? _ring : (_ring = BuildRing(0.82f, 1f, 64));
        internal static Mesh DiscMesh => _disc != null ? _disc : (_disc = BuildRing(0f, 1f, 48));

        static Mesh BuildRing(float inner, float outer, int seg)
        {
            var m = new Mesh { name = "FX Ring", hideFlags = HideFlags.DontSave };
            var v = new Vector3[(seg + 1) * 2];
            var c = new Color[v.Length];
            var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner;
                v[i * 2 + 1] = d * outer;
                c[i * 2] = new Color(1f, 1f, 1f, inner > 0f ? 0.15f : 1f);
                c[i * 2 + 1] = new Color(1f, 1f, 1f, inner > 0f ? 1f : 0.2f);
                if (i == seg) break;
                int k = i * 6, b = i * 2;
                tri[k] = b; tri[k + 1] = b + 2; tri[k + 2] = b + 1;
                tri[k + 3] = b + 1; tri[k + 4] = b + 2; tri[k + 5] = b + 3;
            }
            m.vertices = v;
            m.colors = c;
            m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        static GameObject MeshObject(string name, Mesh mesh, Vector3 pos, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Transparent;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            SetColor(mr, color);
            return go;
        }

        // ------------------------------------------------------------------ one-shot effects

        /// <summary>Expanding ground ring.</summary>
        public static void Shockwave(Vector3 position, float radius, Color color, float duration = 0.55f)
        {
            Emit(new FxEvent { kind = FxKind.Shockwave, position = position, color = color, a = radius, b = duration });
            var go = MeshObject("Shockwave", RingMesh, position + Vector3.up * 0.08f, Hdr(color, 3f, 1f));
            var mr = go.GetComponent<MeshRenderer>();
            var anim = go.AddComponent<FXAnimator>();
            anim.duration = duration;
            anim.update = t =>
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);
                go.transform.localScale = new Vector3(radius * e, 1f, radius * e);
                SetColor(mr, Hdr(color, 3f, 1f - t));
            };
            // A second, slower dust ring
            var dust = MeshObject("Shockwave Dust", DiscMesh, position + Vector3.up * 0.05f, Hdr(color, 0.6f, 0.5f));
            var dmr = dust.GetComponent<MeshRenderer>();
            var d = dust.AddComponent<FXAnimator>();
            d.duration = duration * 1.6f;
            d.update = t =>
            {
                float e = 1f - Mathf.Pow(1f - t, 2f);
                dust.transform.localScale = new Vector3(radius * 0.85f * e, 1f, radius * 0.85f * e);
                SetColor(dmr, Hdr(color, 0.6f, 0.5f * (1f - t)));
            };
        }

        /// <summary>Short point-light flash.</summary>
        public static void Flash(Vector3 position, Color color, float intensity, float range, float duration = 0.25f)
        {
            Emit(new FxEvent { kind = FxKind.Flash, position = position, color = color, a = intensity, b = range, c = duration });
            var go = new GameObject("Flash");
            go.transform.position = position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            var a = go.AddComponent<FXAnimator>();
            a.duration = duration;
            a.update = t => l.intensity = intensity * (1f - t) * (1f - t);
        }

        /// <summary>Shakes the player camera (strength fades with distance from <paramref name="source"/>).</summary>
        public static void Shake(float amplitude, float duration, Vector3 source, float falloffDistance = 25f)
        {
            Emit(new FxEvent { kind = FxKind.Shake, position = source, a = amplitude, b = duration, c = falloffDistance });
            var pc = CityPlayerController.Active;
            if (pc == null || pc.playerCamera == null) return;
            float d = Vector3.Distance(pc.transform.position, source);
            float k = Mathf.Clamp01(1f - d / falloffDistance);
            if (k <= 0f) return;
            var s = pc.playerCamera.GetComponent<CameraShake>();
            if (s == null) s = pc.playerCamera.gameObject.AddComponent<CameraShake>();
            s.Add(amplitude * k, duration);
        }

        /// <summary>Translucent bubble that follows a target (armour / shield abilities).</summary>
        public static GameObject Bubble(Transform follow, Vector3 offset, float radius, Color color, float duration)
        {
            if (Source != null && follow == Source.transform)
                Emit(new FxEvent { kind = FxKind.Bubble, position = offset, color = color, a = radius, b = duration });
            var go = new GameObject("Shield");
            go.transform.SetParent(follow, false);
            go.transform.localPosition = offset;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Transparent;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var a = go.AddComponent<FXAnimator>();
            a.duration = duration;
            a.update = t =>
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
                float fade = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1f - t) / 0.15f);
                go.transform.localScale = Vector3.one * radius * 2f * (0.96f + 0.04f * pulse);
                SetColor(mr, Hdr(color, 1.6f, 0.22f * fade * pulse));
            };
            return go;
        }

        // ------------------------------------------------------------------ sounds (synthesised)

        static AudioClip _roar, _boom, _spit, _splat, _whoosh, _thud;

        public static AudioClip Roar => _roar != null ? _roar : (_roar = Synth("Roar", 1.1f, (t, n) =>
        {
            float env = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-Mathf.Max(0f, t - 0.5f) * 3.5f);
            float f = 70f + 25f * Mathf.Sin(t * 13f);
            return env * (0.55f * Mathf.Sin(t * f * 6.283f) * (0.6f + 0.4f * Mathf.Sin(t * 41f)) + 0.45f * n);
        }, 0.35f));

        public static AudioClip Boom => _boom != null ? _boom : (_boom = Synth("Boom", 0.9f, (t, n) =>
        {
            float env = Mathf.Exp(-t * 5f);
            return env * (0.75f * Mathf.Sin(t * (55f - 25f * t) * 6.283f) + 0.4f * n * Mathf.Exp(-t * 12f));
        }, 0.2f));

        public static AudioClip Spit => _spit != null ? _spit : (_spit = Synth("Spit", 0.28f, (t, n) =>
            Mathf.Exp(-t * 14f) * (0.7f * n + 0.3f * Mathf.Sin(t * 900f * (1f - t)))));

        public static AudioClip Splat => _splat != null ? _splat : (_splat = Synth("Splat", 0.4f, (t, n) =>
            Mathf.Exp(-t * 9f) * (0.8f * n + 0.25f * Mathf.Sin(t * 180f))));

        public static AudioClip Whoosh => _whoosh != null ? _whoosh : (_whoosh = Synth("Whoosh", 0.5f, (t, n) =>
            Mathf.Sin(t / 0.5f * Mathf.PI) * n * 0.6f, 0.15f));

        public static AudioClip Thud => _thud != null ? _thud : (_thud = Synth("Thud", 0.35f, (t, n) =>
            Mathf.Exp(-t * 16f) * (0.8f * Mathf.Sin(t * 95f * 6.283f) + 0.3f * n)));

        /// <summary>Plays a 3D sound at a point.</summary>
        public static void Sound(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            byte id = ClipId(clip);
            if (id != 0) Emit(new FxEvent { kind = FxKind.Sound, clip = id, position = position, a = volume, b = pitch });
            var go = new GameObject("FX Sound");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 70f;
            src.volume = Mathf.Clamp01(volume * HUDAudio.Volume);
            src.pitch = pitch;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        /// <summary>Generates a mono clip. <paramref name="fn"/>(time, smoothed noise) returns a sample in -1..1.</summary>
        static AudioClip Synth(string name, float seconds, Func<float, float, float> fn, float noiseSmoothing = 0.6f)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                noise = Mathf.Lerp(white, noise, noiseSmoothing);
                data[i] = Mathf.Clamp(fn(i / (float)rate, noise), -1f, 1f);
            }
            var clip = AudioClip.Create("Bounty_" + name, n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }

    /// <summary>Runs an effect's update(t) with t going 0..1 over <see cref="duration"/>, then destroys it.</summary>
    public class FXAnimator : MonoBehaviour
    {
        public float duration = 0.5f;
        public Action<float> update;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            float t = Mathf.Clamp01(_t / Mathf.Max(0.01f, duration));
            try { update?.Invoke(t); }
            catch (Exception e) { Debug.LogException(e); Destroy(gameObject); return; }
            if (t >= 1f) Destroy(gameObject);
        }

        /// <summary>Ends the effect early (fades out over 0.2 s).</summary>
        public void Stop()
        {
            float left = duration - _t;
            if (left > 0.2f) _t = duration - 0.2f;
        }
    }

    /// <summary>Additive camera shake on the player camera.</summary>
    public class CameraShake : MonoBehaviour
    {
        float _amp, _end, _duration = 1f;
        Vector3 _offset;

        public void Add(float amplitude, float duration)
        {
            _amp = Mathf.Max(_amp * Mathf.Clamp01((_end - Time.time) / _duration), 0f) + amplitude;
            _duration = Mathf.Max(0.05f, duration);
            _end = Time.time + _duration;
        }

        void LateUpdate()
        {
            transform.localPosition -= _offset;
            _offset = Vector3.zero;
            float left = _end - Time.time;
            if (left <= 0f) return;
            float k = _amp * (left / _duration);
            float t = Time.time * 38f;
            _offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (k * 0.12f);
            transform.localPosition += _offset;
        }

        void OnDisable()
        {
            transform.localPosition -= _offset;
            _offset = Vector3.zero;
        }
    }

    /// <summary>A glowing glob (acid spit etc.) that flies with gravity and hurts the player on contact.</summary>
    public class BountyProjectile : MonoBehaviour
    {
        public float damage = 12f;
        public float gravity = 6f;
        public float radius = 0.16f;
        public Color color = new Color(0.5f, 1f, 0.2f);
        public float puddleRadius = 1.8f, puddleDamagePerSecond = 8f, puddleDuration = 4f;
        public Transform owner;

        Vector3 _velocity, _launchPos, _launchVel;
        float _life = 5f;
        BountyTarget _source;

        public static BountyProjectile Launch(Vector3 position, Vector3 velocity, Transform owner, Color color)
        {
            var go = new GameObject("Projectile");
            go.transform.position = position;
            var p = go.AddComponent<BountyProjectile>();
            p._velocity = p._launchVel = velocity;
            p._launchPos = position;
            p.owner = owner;
            p.color = color;
            p._source = BountyFX.Source;
            p.BuildVisual();
            return p;
        }

        void Start()
        {
            // Co-op: reported on the first frame, once the thrower has set damage and puddle stats.
            if (_source != null)
                BountyFX.EmitFrom(_source, new FxEvent
                {
                    kind = FxKind.Projectile, position = _launchPos, vector = _launchVel, color = color,
                    a = damage, b = gravity, c = puddleRadius, d = puddleDamagePerSecond, e = puddleDuration,
                });
        }

        void BuildVisual()
        {
            var core = new GameObject("Core");
            core.transform.SetParent(transform, false);
            core.transform.localScale = Vector3.one * radius * 2f;
            core.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var mr = core.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ItemPickup.MakeMat(color * 0.4f, color * 4f, 0.9f, 0f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = BountyFX.Transparent;
            trail.time = 0.22f;
            trail.startWidth = radius * 1.6f;
            trail.endWidth = 0f;
            trail.startColor = BountyFX.Hdr(color, 2f, 1f);
            trail.endColor = color.WithAlpha(0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var l = gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = 3.5f;
            l.intensity = 2.5f;
            l.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            var core = transform.Find("Core");
            if (core != null)
            {
                var mr = core.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null) Destroy(mr.sharedMaterial);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f) { Destroy(gameObject); return; }
            _velocity += Vector3.down * gravity * dt;
            var from = transform.position;
            var step = _velocity * dt;
            var hits = Physics.SphereCastAll(from, radius, step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestD = float.MaxValue;
            foreach (var h in hits)
            {
                if (owner != null && h.collider.transform.IsChildOf(owner)) continue;
                if (h.distance < bestD) { bestD = h.distance; best = h; }
            }
            if (best.collider != null)
            {
                Impact(best.point == Vector3.zero ? from : best.point, best.normal, best.collider);
                return;
            }
            transform.position = from + step;
        }

        void Impact(Vector3 point, Vector3 normal, Collider hit)
        {
            var player = hit.GetComponentInParent<PlayerHealth>();
            // Not while the hunter is out of the game (a film is playing: their controls are off).
            var walker = player != null ? player.GetComponent<CityPlayerController>() : null;
            if (player != null && (walker == null || walker.enabled)) player.TakeDamage(damage, point, _velocity.normalized);
            BountyFX.Sound(BountyFX.Splat, point, 0.8f, UnityEngine.Random.Range(0.9f, 1.15f));
            BountyFX.Flash(point + normal * 0.2f, color, 3f, 4f, 0.3f);
            // Burning puddle on the ground (or under the player).
            Vector3 ground = point;
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore) &&
                (owner == null || !g.collider.transform.IsChildOf(owner)) && g.collider.GetComponentInParent<PlayerHealth>() == null)
                ground = g.point;
            if (puddleDuration > 0f) BountyHazard.Create(ground, puddleRadius, puddleDamagePerSecond, puddleDuration, color);
            Destroy(gameObject);
        }
    }

    /// <summary>A burning patch on the ground that hurts the player standing in it.</summary>
    public class BountyHazard : MonoBehaviour
    {
        public float radius = 1.8f, damagePerSecond = 8f, duration = 4f;
        public Color color = new Color(0.5f, 1f, 0.2f);
        float _age, _tick;
        MeshRenderer _mr;

        public static BountyHazard Create(Vector3 position, float radius, float dps, float duration, Color color)
        {
            var go = new GameObject("Hazard");
            go.transform.position = position + Vector3.up * 0.04f;
            go.transform.localScale = new Vector3(radius, 1f, radius);
            go.AddComponent<MeshFilter>().sharedMesh = BountyFX.DiscMesh;
            var h = go.AddComponent<BountyHazard>();
            h._mr = go.AddComponent<MeshRenderer>();
            h._mr.sharedMaterial = BountyFX.Transparent;
            h._mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.radius = radius;
            h.damagePerSecond = dps;
            h.duration = duration;
            h.color = color;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = radius * 2f;
            l.intensity = 0.8f;
            l.shadows = LightShadows.None;
            return h;
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (_age >= duration) { Destroy(gameObject); return; }
            float fade = Mathf.Clamp01(_age / 0.15f) * Mathf.Clamp01((duration - _age) / 0.6f);
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 7f + transform.position.x);
            BountyFX.SetColor(_mr, BountyFX.Hdr(color, 0.9f * pulse, 0.32f * fade));
            _tick -= Time.deltaTime;
            if (_tick > 0f) return;
            _tick = 0.25f;
            var pc = CityPlayerController.Active;
            if (pc == null) return;
            var d = pc.transform.position - transform.position;
            if (Mathf.Abs(d.y) < 1.2f && new Vector2(d.x, d.z).magnitude < radius)
            {
                var hp = pc.GetComponent<PlayerHealth>();
                if (hp != null) hp.TakeDamage(damagePerSecond * 0.25f, pc.transform.position, Vector3.up);
            }
        }
    }
}
