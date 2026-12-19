using System.Collections.Generic;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// Building blocks for the story cutscenes: plain shapes, lights, text floating in the world, flickering fires,
    /// the daughter's teddy bear and a few made-in-code sounds. Everything is built under a set root and thrown
    /// away with it.
    /// </summary>
    public static class CineKit
    {
        // ================================================================== shapes

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 size, Material m, Quaternion? rot, bool shadows)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            // Disabled at once, not just destroyed (that waits for the end of the frame): the arena tidy-up that runs
            // in the same frame then doesn't mistake looks-only shapes for walls and furniture.
            if (col != null) { col.enabled = false; Object.Destroy(col); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Material m, Quaternion? rot = null, bool shadows = true) =>
            Prim(PrimitiveType.Cube, parent, localPos, size, m, rot, shadows);

        public static GameObject Ball(Transform parent, Vector3 localPos, float diameter, Material m, bool shadows = false) =>
            Prim(PrimitiveType.Sphere, parent, localPos, Vector3.one * diameter, m, null, shadows);

        /// <summary>A cylinder standing on <paramref name="localPos"/> (its base), <paramref name="height"/> tall.</summary>
        public static GameObject Pillar(Transform parent, Vector3 localPos, float diameter, float height, Material m, bool shadows = true) =>
            Prim(PrimitiveType.Cylinder, parent, localPos + Vector3.up * (height * 0.5f), new Vector3(diameter, height * 0.5f, diameter), m, null, shadows);

        /// <summary>A flat rectangle facing along <paramref name="facing"/> (a screen, a sign, a poster).</summary>
        public static GameObject Panel(Transform parent, Vector3 localPos, Vector2 size, Vector3 facing, Material m)
        {
            var go = Prim(PrimitiveType.Quad, parent, localPos, new Vector3(size.x, size.y, 1f), m, Quaternion.LookRotation(-facing, Vector3.up), false);
            return go;
        }

        public static Material Lit(Color c, float metallic = 0f, float smooth = 0.35f) => DistrictMaterials.Lit(c, metallic, smooth);
        public static Material Glow(Color c, float intensity = 4f) => DistrictMaterials.Glow(c, intensity);
        public static Material Holo(Color c, float intensity = 1.6f) => DistrictMaterials.Hologram(c, intensity);

        // ================================================================== lights

        public static Light Point(Transform parent, Vector3 localPos, Color c, float intensity, float range, bool shadows = false)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        public static Light Spot(Transform parent, Vector3 localPos, Vector3 localDir, Color c, float intensity, float range, float angle, bool shadows = true)
        {
            var go = new GameObject("Spot");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(localDir.normalized, Mathf.Abs(localDir.normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.55f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        // URP lights fall off with the square of distance, so a plain intensity means little on its own. These two
        // work it out from how bright the light should be where it lands (about 1 = a well-lit face).

        /// <summary>A spot from <paramref name="localPos"/> aimed at <paramref name="localTarget"/>, giving it about <paramref name="lux"/>.</summary>
        public static Light SpotAt(Transform parent, Vector3 localPos, Vector3 localTarget, Color c, float lux, float angle, bool shadows = false)
        {
            float d = Mathf.Max(0.5f, Vector3.Distance(localPos, localTarget));
            return Spot(parent, localPos, localTarget - localPos, c, lux * d * d, d * 2f, angle, shadows);
        }

        /// <summary>A point light giving about <paramref name="lux"/> at <paramref name="distance"/> metres.</summary>
        public static Light PointAt(Transform parent, Vector3 localPos, Color c, float lux, float distance, bool shadows = false)
        {
            float d = Mathf.Max(0.3f, distance);
            return Point(parent, localPos, c, lux * d * d, d * 2.2f, shadows);
        }

        /// <summary>
        /// A fire <paramref name="size"/> metres tall: a cluster of flickering flame tongues (orange outside, yellow at
        /// the heart) over glowing embers, and an orange light. <paramref name="power"/> sets how brightly it lights
        /// things about two metres away (1 = gently, 5 = a burning car).
        /// </summary>
        public static Flicker Fire(Transform parent, Vector3 localPos, float size, float power = 3f)
        {
            var go = new GameObject("Fire");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var outer = Glow(new Color(1f, 0.26f, 0.04f), 2.2f);
            var inner = Glow(new Color(1f, 0.6f, 0.16f), 2.6f);
            var flames = new List<Transform>();
            int n = size < 0.4f ? 3 : 6;
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n + Random.value * 0.15f) * Mathf.PI * 2f;
                float r = i == 0 ? 0f : size * (0.14f + Random.value * 0.14f);
                float h = size * (i == 0 ? 1f : 0.45f + Random.value * 0.45f);
                float w = size * (0.15f + Random.value * 0.1f);
                var t = Ball(go.transform, new Vector3(Mathf.Cos(a) * r, h * 0.45f, Mathf.Sin(a) * r), 1f, outer).transform;
                t.localScale = new Vector3(w, h, w);
                t.localRotation = Quaternion.Euler((Random.value - 0.5f) * 22f, 0f, (Random.value - 0.5f) * 22f);
                flames.Add(t);
            }
            for (int i = 0; i < 2; i++)
            {
                float h = size * (0.42f - i * 0.12f);
                var t = Ball(go.transform, new Vector3((Random.value - 0.5f) * size * 0.1f, h * 0.45f, (Random.value - 0.5f) * size * 0.1f), 1f, inner).transform;
                t.localScale = new Vector3(size * 0.11f, h, size * 0.11f);
                flames.Add(t);
            }
            var embers = Ball(go.transform, Vector3.up * size * 0.02f, 1f, Glow(new Color(1f, 0.2f, 0.04f), 1.4f)).transform;
            embers.localScale = new Vector3(size * 0.85f, size * 0.07f, size * 0.85f);
            var l = PointAt(go.transform, Vector3.up * Mathf.Max(size * 0.6f, 0.35f), new Color(1f, 0.5f, 0.18f), power * 0.8f, 2f);
            l.range = Mathf.Max(l.range, 4f + size * 8f);
            var f = go.AddComponent<Flicker>();
            f.light = l;
            f.baseIntensity = l.intensity;
            f.flames = flames.ToArray();
            return f;
        }

        /// <summary>Makes a light (and flame shapes) flicker like fire, each flame on its own beat.</summary>
        public class Flicker : MonoBehaviour
        {
            public Light light;
            public float baseIntensity = 3f, amount = 0.4f, speed = 7f;
            public Transform[] flames;
            Vector3[] _rest;
            Quaternion[] _tilt;
            float _seed;

            void Start()
            {
                _seed = Random.value * 100f;
                if (flames == null) return;
                _rest = new Vector3[flames.Length];
                _tilt = new Quaternion[flames.Length];
                for (int i = 0; i < flames.Length; i++)
                    if (flames[i] != null) { _rest[i] = flames[i].localScale; _tilt[i] = flames[i].localRotation; }
            }

            void Update()
            {
                float t = Time.unscaledTime * speed + _seed;
                float n = Mathf.PerlinNoise(t, _seed) * 0.7f + Mathf.PerlinNoise(t * 2.3f, _seed + 7f) * 0.3f;
                if (light != null) light.intensity = baseIntensity * (1f - amount + amount * 2f * n);
                if (flames == null || _rest == null) return;
                for (int i = 0; i < flames.Length; i++)
                {
                    if (flames[i] == null) continue;
                    float k = Mathf.PerlinNoise(t * 1.4f + i * 3.1f, _seed + i);
                    float sway = (Mathf.PerlinNoise(t * 0.8f + i, _seed - i) - 0.5f) * 16f;
                    flames[i].localScale = Vector3.Scale(_rest[i], new Vector3(1.1f - 0.2f * k, 0.65f + 0.7f * k, 1.1f - 0.2f * k));
                    flames[i].localRotation = _tilt[i] * Quaternion.Euler(sway, 0f, sway * 0.6f);
                }
            }
        }

        // ================================================================== text in the world

        /// <summary>
        /// Text floating in the world (signs, monitors, holograms). <paramref name="facing"/> is the way the viewer
        /// looks at it; <paramref name="height"/> is the size of one line in metres.
        /// </summary>
        public static Text Text3D(Transform parent, Vector3 localPos, Vector3 facing, string text, float height, Color color,
                                  Font font = null, float width = 4f, TextAnchor align = TextAnchor.MiddleCenter, int lines = 1)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            const float px = 100f;   // canvas units per metre
            rt.sizeDelta = new Vector2(width * px, height * px * 1.3f * Mathf.Max(1, lines));
            rt.localScale = Vector3.one / px;
            int size = Mathf.Max(1, Mathf.RoundToInt(height * px));
            // Rasterise the glyphs at 64 px or more: small labels (a 6 cm line is a 6 px font) blur in close-ups.
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = Mathf.Clamp(Mathf.Ceil(64f / size), 1f, 64f);
            var t = DeviceUI.Text(rt, text, font != null ? font : DeviceFonts.Display, size, color, align, true, "Label");
            t.rectTransform.FillParent();
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        // ================================================================== props

        /// <summary>The daughter's teddy bear (the same model as the item), <paramref name="height"/> metres tall, feet on the origin.</summary>
        public static GameObject TeddyBear(Transform parent, Vector3 localPos, Quaternion localRot, float height = 0.24f)
        {
            var go = new GameObject("Teddy Bear");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var item = GameMenu.SaveSystem.FindItem("Trinket_TeddyBear");
            var model = ItemModels.Get(ItemIconShape.TeddyBear);
            if (model == null || model.body == null) return go;
            var mesh = new GameObject("Model");
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localScale = Vector3.one * (height / Mathf.Max(0.05f, model.bounds.max.y));
            mesh.AddComponent<MeshFilter>().sharedMesh = model.body;
            var mr = mesh.AddComponent<MeshRenderer>();
            mr.sharedMaterials = ItemModels.Materials(item, model.bodySlots);
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        /// <summary>A person in plain clothes (crowds, staff). Feet on the holder, facing its forward; posed even off camera.</summary>
        public static Bounties.BountyRig Person(Transform parent, Vector3 localPos, float yaw, HumanLook look, string name = "Person", float scale = 1f)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = Vector3.one * scale;
            var rig = HumanFactory.Create(look, holder, "Body");
            if (rig != null) rig.AlwaysPose = true;
            return rig;
        }

        /// <summary>The player's own character (the one picked on the select screen).</summary>
        public static Bounties.BountyRig Hero(Transform parent, Vector3 localPos, float yaw, Characters.CharacterDefinition def, string name = "You")
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var rig = Characters.CharacterModels.Spawn(def, holder, 0.6f);
            if (rig != null) rig.AlwaysPose = true;
            return rig;
        }

        // ================================================================== sounds (made in code, cached)

        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clips.Clear();

        static AudioClip Make(string name, float seconds, System.Func<float, float> f, bool loop = false)
        {
            if (Clips.TryGetValue(name, out var c) && c != null) return c;
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)rate);
            if (loop)
            {
                // Crossfade the ends so the loop has no click.
                int fade = Mathf.Min(n / 8, rate / 4);
                for (int i = 0; i < fade; i++)
                {
                    float a = i / (float)fade;
                    data[i] = data[i] * a + data[n - fade + i] * (1f - a);
                }
                System.Array.Resize(ref data, n - fade);
                n -= fade;
            }
            c = AudioClip.Create("Cine " + name, n, 1, rate, false);
            c.SetData(data, 0);
            Clips[name] = c;
            return c;
        }

        static uint _noise = 22222u;
        static float Noise()
        {
            _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
            return (_noise & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
        }

        /// <summary>A slow, dark synth pad (minor chord, breathing), loops.</summary>
        public static AudioClip Drone => Make("Drone", 12f, t =>
        {
            float breathe = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2f / 6f);
            float s = 0f;
            float[] f = { 55f, 65.4f, 82.4f, 110f, 130.8f };
            for (int i = 0; i < f.Length; i++)
            {
                float detune = 1f + 0.003f * Mathf.Sin(t * (0.3f + i * 0.11f));
                s += Mathf.Sin(t * f[i] * detune * Mathf.PI * 2f) * (i == 0 ? 0.32f : 0.16f);
                s += Mathf.Sin(t * f[i] * 2.003f * Mathf.PI * 2f) * 0.04f;
            }
            return s * breathe * 0.32f;
        }, true);

        /// <summary>A deep cinematic hit (title cards).</summary>
        public static AudioClip Boom => Make("Boom", 3.2f, t =>
        {
            float env = Mathf.Exp(-t * 1.6f);
            float pitch = 46f * Mathf.Exp(-t * 0.8f) + 28f;
            float body = Mathf.Sin(t * pitch * Mathf.PI * 2f) * env;
            float air = Noise() * Mathf.Exp(-t * 6f) * 0.25f;
            return Mathf.Clamp((body * 0.9f + air) * 0.8f, -1f, 1f);
        });

        /// <summary>Car crash: a crunch of noise and metal.</summary>
        public static AudioClip Crash => Make("Crash", 2.6f, t =>
        {
            float env = Mathf.Exp(-t * 2.2f);
            float crunch = Noise() * env;
            float metal = (Mathf.Sin(t * 410f * Mathf.PI * 2f) + Mathf.Sin(t * 677f * Mathf.PI * 2f) * 0.7f + Mathf.Sin(t * 1130f * Mathf.PI * 2f) * 0.4f) * Mathf.Exp(-t * 3.5f) * 0.35f;
            float thump = Mathf.Sin(t * 50f * Mathf.PI * 2f) * Mathf.Exp(-t * 5f);
            float glass = t > 0.15f ? Noise() * Mathf.Exp(-(t - 0.15f) * 5f) * 0.3f * (Mathf.Sin(t * 5300f) > 0.6f ? 1f : 0.2f) : 0f;
            return Mathf.Clamp(crunch * 0.6f + metal + thump * 0.8f + glass, -1f, 1f) * 0.85f;
        });

        /// <summary>A heart monitor beep.</summary>
        public static AudioClip Beep => Make("Beep", 0.16f, t => Mathf.Sin(t * 1000f * Mathf.PI * 2f) * Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((0.16f - t) / 0.03f) * 0.35f);

        /// <summary>A horn that grows louder (the truck in the crash).</summary>
        public static AudioClip Horn => Make("Horn", 1.6f, t =>
        {
            float env = Mathf.Clamp01(t / 1.2f);
            env *= env;
            float s = Mathf.Sign(Mathf.Sin(t * 311f * Mathf.PI * 2f)) * 0.5f + Mathf.Sign(Mathf.Sin(t * 370f * Mathf.PI * 2f)) * 0.5f;
            return s * env * 0.32f;
        });

        /// <summary>A system chime (the boot overlay).</summary>
        public static AudioClip Chime => Make("Chime", 0.9f, t =>
        {
            float a = Mathf.Sin(t * 880f * Mathf.PI * 2f) * Mathf.Exp(-t * 6f);
            float b = t > 0.12f ? Mathf.Sin(t * 1318.5f * Mathf.PI * 2f) * Mathf.Exp(-(t - 0.12f) * 5f) : 0f;
            return (a + b) * 0.25f;
        });

        /// <summary>Road rumble inside a moving car, loops.</summary>
        public static AudioClip Road => Make("Road", 4f, t =>
        {
            float n = Noise();
            _roadLp += (n - _roadLp) * 0.02f;
            return _roadLp * 1.4f + Mathf.Sin(t * 38f * Mathf.PI * 2f) * 0.05f;
        }, true);
        static float _roadLp;
    }
}
