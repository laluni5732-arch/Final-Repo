using System.Collections;
using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// The films on the memory chips the 40 story missions hand out on the way through the city: the hospital's
    /// maintenance log, Stalbert's rally tape, the birthday, the pirate broadcast, the bill, the old flat, the war
    /// frame's black box, Hunter 0417, the gold watch, trial forty and Kalisky's private notes. Same rules as the
    /// other memories (<see cref="MemoryFilm"/>): built in code on a set high above the city, hold Space to skip.
    /// </summary>
    public partial class IntroCinematic
    {
        // ================================================================== cast

        /// <summary>The father before HSC rebuilt him (the old memories): a man in a suit and his blue tie.</summary>
        static BountyRig HumanDad(Transform parent, Vector3 pos, float yaw, string name = "Father", float scale = 1f) => CineKit.Person(parent, pos, yaw, new HumanLook
        {
            build = HumanBuild.Male, outfit = Outfit.Suit, hairStyle = 0, scale = 1.02f,
            skin = new Color(0.74f, 0.55f, 0.43f), hair = new Color(0.09f, 0.065f, 0.05f),
            top = new Color(0.17f, 0.18f, 0.21f), bottom = new Color(0.15f, 0.16f, 0.19f), shoes = new Color(0.04f, 0.035f, 0.03f),
            accent = new Color(0.2f, 0.4f, 0.82f),   // the blue tie
        }, name, scale);

        static HumanLook KaliskyLook()
        {
            var l = HumanFactory.Staff(Outfit.Doctor, 7);
            l.build = HumanBuild.Male;
            l.hairStyle = 0;
            l.hair = new Color(0.55f, 0.55f, 0.56f);
            return l;
        }

        static HumanLook NurseLook()
        {
            var l = HumanFactory.Staff(Outfit.Nurse, 11);
            l.build = HumanBuild.Female;
            return l;
        }

        static HumanLook CollectorLook() => new HumanLook
        {
            build = HumanBuild.Male, outfit = Outfit.Coat, scale = 1.06f, hairStyle = 0,
            skin = new Color(0.62f, 0.46f, 0.36f), hair = new Color(0.04f, 0.035f, 0.035f),
            top = new Color(0.05f, 0.05f, 0.06f), bottom = new Color(0.04f, 0.04f, 0.05f), shoes = new Color(0.02f, 0.02f, 0.02f),
            accent = new Color(0.8f, 0.1f, 0.15f), glow = new Color(0.7f, 0.06f, 0.12f),
        };

        static HumanLook TechLook(int seed)
        {
            var l = HumanFactory.Staff(Outfit.Doctor, seed);
            l.top = l.bottom = new Color(0.07f, 0.075f, 0.085f);
            l.glow = new Color(0.3f, 0.85f, 1f);
            return l;
        }

        /// <summary>An old war cyborg (the decommissioned frames).</summary>
        static HumanLook FrameLook(int i) => new HumanLook
        {
            build = HumanBuild.Heavy, outfit = i % 2 == 0 ? Outfit.Worker : Outfit.Jacket, hairStyle = 2, scale = 1.04f,
            skin = new Color(0.42f, 0.4f, 0.38f), hair = new Color(0.1f, 0.1f, 0.1f),
            top = new Color(0.2f, 0.19f, 0.17f), bottom = new Color(0.13f, 0.13f, 0.13f), shoes = new Color(0.05f, 0.05f, 0.05f),
            accent = new Color(0.5f, 0.32f, 0.2f), glow = new Color(1f, 0.45f, 0.12f),
        };

        // ================================================================== framing

        static Vector3 Dir(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        /// <summary>A point in front of someone's face: <paramref name="dist"/> the way they face, <paramref name="side"/> to their right.</summary>
        static Vector3 Front(Vector3 head, Vector3 facing, float dist, float side = 0f, float up = 0f)
        {
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, facing);
            return head + facing * dist + right * side + Vector3.up * up;
        }

        /// <summary>A slow push in on a face, from in front and a little to the side.</summary>
        void Close(float seconds, Vector3 head, Vector3 facing, float dist = 1.15f, float side = 0.32f, float fov = 30f)
        {
            head += Vector3.up * 0.1f;   // the rig's head point is where the head meets the neck: aim at the eyes, from eye level
            Shot(seconds, Front(head, facing, dist, side, 0.05f), head, Front(head, facing, dist * 0.84f, side * 0.84f, 0.04f), head, fov, fov - 3f);
        }

        /// <summary>
        /// A slow push in on a <see cref="Monitor"/>'s screen that keeps the whole screen in frame (closer, the text
        /// fills the frame and its glyphs blur).
        /// </summary>
        void MonitorShot(float seconds, Transform monitor, Vector3 normal)
        {
            if (monitor == null) return;
            var m = monitor.position + Vector3.up * 1.45f;
            normal.y = 0f;
            normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.back;
            Shot(seconds, m + normal * 2.05f + Vector3.up * 0.06f, m, m + normal * 1.8f + Vector3.up * 0.04f, m, 34f, 32f);
        }

        /// <summary>The wipe chair's occupant from the front, low enough that the halo over his head reads as a ring.</summary>
        void SubjectShot(float seconds, Vector3 head, float dist, float side)
        {
            var at = head + Vector3.up * 0.18f;
            Shot(seconds, head + new Vector3(side, -0.02f, dist), at, head + new Vector3(side * 0.85f, -0.02f, dist * 0.85f), at, 36f, 33f);
        }

        static void Seat(BountyRig rig, Vector3 hip)
        {
            if (rig == null || rig.Root == null) return;
            rig.Root.localPosition = hip - Vector3.up * rig.HipHeight;
            rig.Sit = 1f;
        }

        static void LookAt(BountyRig rig, Vector3 at)
        {
            if (rig == null) return;
            rig.HasLookTarget = true;
            rig.LookTarget = at;
        }

        /// <summary>Hides or shows a person (their holder, so nothing of them is left behind).</summary>
        static void Show(BountyRig rig, bool on)
        {
            if (rig == null) return;
            (rig.Root != null ? rig.Root : rig.transform).gameObject.SetActive(on);
        }

        /// <summary>A flat ring of <paramref name="n"/> short bars around a vertical axis (a hollow halo, not a disc).</summary>
        static Transform GlowRing(Transform parent, Vector3 center, float radius, float thickness, Material m, int n = 24)
        {
            var ring = new GameObject("Ring").transform;
            ring.SetParent(parent, false);
            ring.localPosition = center;
            float seg = 2f * Mathf.PI * radius / n * 1.08f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                CineKit.Box(ring, p, new Vector3(thickness, thickness, seg), m, Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))), false);
            }
            return ring;
        }

        /// <summary>A box room: floor, ceiling, and walls on all four sides (cameras stay inside it).</summary>
        static void Room(Transform s, float w, float d, float h, Material floor, Material wall, Material ceiling)
        {
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.2f, d), floor, shadows: false);
            if (ceiling != null) CineKit.Box(s, new Vector3(0f, h + 0.05f, 0f), new Vector3(w, 0.1f, d), ceiling, shadows: false);
            CineKit.Box(s, new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, 0.2f), wall);
            CineKit.Box(s, new Vector3(0f, h * 0.5f, -d * 0.5f), new Vector3(w, h, 0.2f), wall);
            CineKit.Box(s, new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.2f, h, d), wall);
            CineKit.Box(s, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.2f, h, d), wall);
        }

        /// <summary>Waits two frames so freshly posed people (sitting, lying down) have their heads where they will stay.</summary>
        IEnumerator Settle()
        {
            yield return null;
            yield return null;
        }

        /// <summary>Turns something round its local up axis (a clock's hands, a radar), smoothly or in ticks.</summary>
        class Spin : MonoBehaviour
        {
            public Vector3 axis = Vector3.up;
            public float degreesPerSecond = 6f;
            public float tick;   // > 0: jumps every tick seconds

            float _acc;

            void Update()
            {
                if (tick <= 0f) { transform.Rotate(axis, degreesPerSecond * Time.unscaledDeltaTime, Space.Self); return; }
                _acc += Time.unscaledDeltaTime;
                while (_acc >= tick) { _acc -= tick; transform.Rotate(axis, degreesPerSecond * tick, Space.Self); }
            }
        }

        /// <summary>A light that blinks on and off (a mast's warning light).</summary>
        class Blink : MonoBehaviour
        {
            public Light light;
            public GameObject bulb;
            public float period = 1.4f, on = 0.35f;

            void Update()
            {
                bool lit = Mathf.Repeat(Time.unscaledTime, period) < on;
                if (light != null) light.enabled = lit;
                if (bulb != null && bulb.activeSelf != lit) bulb.SetActive(lit);
            }
        }

        // ================================================================== the Slums flat (birthday, home, the watch, the backups)

        sealed class HomeRefs
        {
            public Transform s;
            public Light lamp, neon;
            public GameObject windowGlow, lampPole, lampShade;
        }

        /// <summary>
        /// The small flat above the laundromat, years ago: couch and lamp by the north wall, the rainy window with the
        /// laundromat's pink sign below it, a kitchen along the east wall and a table for two.
        /// </summary>
        HomeRefs HomeSet(string name, bool morning)
        {
            var h = new HomeRefs();
            var s = h.s = NewSet(name);
            if (morning)
                Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.1f, 0.1f, 0.11f), 0.01f,
                      new Color(0.4f, 0.42f, 0.46f), new Color(0.3f, 0.28f, 0.26f), new Color(0.08f, 0.07f, 0.06f));
            else
                Stage(new Color(0.02f, 0.015f, 0.012f), new Color(0.04f, 0.03f, 0.02f), 0.01f,
                      new Color(0.32f, 0.24f, 0.18f), new Color(0.22f, 0.16f, 0.12f), new Color(0.06f, 0.05f, 0.04f));
            var floor = CineKit.Lit(new Color(0.25f, 0.16f, 0.1f), 0f, 0.45f);
            var wall = CineKit.Lit(new Color(0.42f, 0.33f, 0.26f), 0f, 0.2f);
            Room(s, 7.2f, 7.2f, 2.8f, floor, wall, CineKit.Lit(new Color(0.3f, 0.26f, 0.22f)));
            var wood = CineKit.Lit(new Color(0.22f, 0.13f, 0.08f), 0f, 0.4f);
            var dark = CineKit.Lit(new Color(0.1f, 0.08f, 0.06f));
            // The window (north), its frame and sill, the rain running down it.
            var winCol = morning ? new Color(0.75f, 0.8f, 0.88f) : new Color(0.13f, 0.22f, 0.45f);
            h.windowGlow = CineKit.Box(s, new Vector3(0.8f, 1.6f, 3.49f), new Vector3(1.6f, 1.1f, 0.02f), CineKit.Glow(winCol, morning ? 1.6f : 1.2f), shadows: false);
            CineKit.Box(s, new Vector3(0.8f, 1.6f, 3.47f), new Vector3(0.05f, 1.1f, 0.05f), dark, shadows: false);
            CineKit.Box(s, new Vector3(0.8f, 1.6f, 3.47f), new Vector3(1.6f, 0.05f, 0.05f), dark, shadows: false);
            CineKit.Box(s, new Vector3(0.8f, 1.02f, 3.4f), new Vector3(1.8f, 0.05f, 0.2f), wood);
            CineKit.Box(s, new Vector3(0.8f, 2.18f, 3.47f), new Vector3(1.75f, 0.06f, 0.06f), dark, shadows: false);
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(0.8f + side * 0.83f, 1.6f, 3.47f), new Vector3(0.06f, 1.2f, 0.06f), dark, shadows: false);
            if (!morning)
            {
                var drop = CineKit.Glow(new Color(0.5f, 0.6f, 0.85f), 0.9f);
                var rng = new System.Random(44);
                for (int i = 0; i < 16; i++)
                {
                    var d = CineKit.Box(s, new Vector3(0.05f + (float)rng.NextDouble() * 1.5f, 1.1f + (float)rng.NextDouble() * 1.0f, 3.465f), new Vector3(0.006f, 0.07f + (float)rng.NextDouble() * 0.08f, 0.004f), drop, shadows: false);
                    var mv = d.AddComponent<Mover>();
                    mv.velocity = new Vector3(0f, -(0.25f + (float)rng.NextDouble() * 0.4f), 0f);
                    mv.wrapAxis = 1;
                    mv.wrapMin = 1.08f;
                    mv.wrapSpan = 1.04f;
                }
                // The laundromat's sign under the window, its pink on the glass and the ceiling.
                h.neon = CineKit.PointAt(s, new Vector3(0.8f, 1.0f, 3.25f), new Color(1f, 0.3f, 0.6f), 0.5f, 1.6f);
                var f = h.neon.gameObject.AddComponent<CineKit.Flicker>();
                f.light = h.neon;
                f.baseIntensity = h.neon.intensity;
                f.amount = 0.15f;
                f.speed = 2f;
                CineKit.Box(s, new Vector3(0.8f, 1.11f, 3.47f), new Vector3(1.5f, 0.012f, 0.01f), CineKit.Glow(new Color(1f, 0.3f, 0.6f), 2.5f), shadows: false);
            }
            else
                CineKit.SpotAt(s, new Vector3(0.8f, 2.4f, 3.3f), new Vector3(1.6f, 0.7f, 0.5f), new Color(0.85f, 0.9f, 1f), 1.1f, 70f, true);
            // Couch, cushions and a blanket.
            var couch = CineKit.Lit(new Color(0.35f, 0.12f, 0.1f), 0f, 0.3f);
            CineKit.Box(s, new Vector3(-1.2f, 0.25f, 2.6f), new Vector3(2.2f, 0.5f, 0.9f), couch);
            CineKit.Box(s, new Vector3(-1.2f, 0.65f, 3.0f), new Vector3(2.2f, 0.7f, 0.25f), couch);
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(-1.2f + side * 1.05f, 0.62f, 2.6f), new Vector3(0.14f, 0.28f, 0.9f), couch);
            CineKit.Box(s, new Vector3(-0.45f, 0.53f, 2.62f), new Vector3(0.6f, 0.05f, 0.7f), CineKit.Lit(new Color(0.55f, 0.45f, 0.25f), 0f, 0.1f), Quaternion.Euler(0f, 8f, 0f));
            // Lamp.
            h.lampPole = CineKit.Pillar(s, new Vector3(1.6f, 0f, 2.6f), 0.08f, 1.5f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.6f, 0.5f));
            h.lampShade = CineKit.Ball(s, new Vector3(1.6f, 1.55f, 2.6f), 0.35f, CineKit.Glow(new Color(1f, 0.75f, 0.45f), 2f));
            h.lamp = CineKit.PointAt(s, new Vector3(1.6f, 1.5f, 2.4f), new Color(1f, 0.72f, 0.45f), 0.9f, 2.2f, true);
            CineKit.PointAt(s, new Vector3(-1f, 2.4f, 0.5f), new Color(1f, 0.85f, 0.7f), 0.4f, 2.6f);
            // Rug and coffee table.
            CineKit.Box(s, new Vector3(-1.0f, 0.005f, 1.4f), new Vector3(2.8f, 0.01f, 1.8f), CineKit.Lit(new Color(0.32f, 0.12f, 0.1f), 0f, 0.05f), shadows: false);
            CineKit.Box(s, new Vector3(-1.2f, 0.42f, 1.6f), new Vector3(1.0f, 0.05f, 0.55f), wood);
            foreach (var (x, z) in new[] { (-1.62f, 1.38f), (-0.78f, 1.38f), (-1.62f, 1.82f), (-0.78f, 1.82f) })
                CineKit.Box(s, new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.4f, 0.05f), wood);
            // Kitchen along the east wall, the fridge with her drawing on it.
            CineKit.Box(s, new Vector3(3.2f, 0.45f, 0.2f), new Vector3(0.6f, 0.9f, 2.4f), CineKit.Lit(new Color(0.55f, 0.52f, 0.46f), 0f, 0.3f));
            CineKit.Box(s, new Vector3(3.2f, 0.92f, 0.2f), new Vector3(0.64f, 0.04f, 2.44f), CineKit.Lit(new Color(0.2f, 0.2f, 0.21f), 0.2f, 0.6f));
            CineKit.Box(s, new Vector3(3.3f, 1.9f, 0.2f), new Vector3(0.4f, 0.6f, 2.4f), CineKit.Lit(new Color(0.5f, 0.47f, 0.42f)));
            CineKit.Box(s, new Vector3(3.15f, 0.9f, -1.5f), new Vector3(0.7f, 1.8f, 0.7f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 0.2f, 0.6f));
            CineKit.Panel(s, new Vector3(2.795f, 1.25f, -1.45f), new Vector2(0.28f, 0.22f), Vector3.left, CineKit.Lit(new Color(0.95f, 0.93f, 0.85f)));
            CineKit.Text3D(s, new Vector3(2.79f, 1.25f, -1.45f), Vector3.right, "DADDY\n+ ME", 0.06f, new Color(0.9f, 0.3f, 0.45f), DeviceFonts.Heavy, 0.26f, TextAnchor.MiddleCenter, 2);
            // A table for two by the kitchen.
            CineKit.Box(s, new Vector3(1.7f, 0.74f, 0.4f), new Vector3(0.9f, 0.04f, 0.7f), wood);
            CineKit.Box(s, new Vector3(1.7f, 0.37f, 0.4f), new Vector3(0.08f, 0.72f, 0.08f), wood);
            foreach (float cz in new[] { -0.2f, 1.0f })
            {
                CineKit.Box(s, new Vector3(1.7f, 0.45f, cz), new Vector3(0.42f, 0.04f, 0.42f), wood);
                CineKit.Box(s, new Vector3(1.7f, 0.22f, cz), new Vector3(0.05f, 0.44f, 0.05f), wood);
                float back = cz < 0.4f ? -0.2f : 0.2f;
                CineKit.Box(s, new Vector3(1.7f, 0.72f, cz + back), new Vector3(0.42f, 0.5f, 0.04f), wood);
            }
            // A framed photo on the west wall: the two of them, a long time ago.
            CineKit.Box(s, new Vector3(-3.48f, 1.55f, 0.6f), new Vector3(0.03f, 0.42f, 0.55f), dark);
            CineKit.Panel(s, new Vector3(-3.46f, 1.55f, 0.6f), new Vector2(0.47f, 0.34f), Vector3.right, CineKit.Glow(new Color(0.55f, 0.42f, 0.3f), 0.35f));
            return h;
        }

        // ================================================================== wipe-log: weekly maintenance

        IEnumerator MemWipeLog(MemoryRecord rec)
        {
            var s = NewSet("mem-wipe");
            Stage(new Color(0.02f, 0.04f, 0.045f), new Color(0.04f, 0.07f, 0.08f), 0.02f,
                  new Color(0.34f, 0.44f, 0.46f), new Color(0.22f, 0.29f, 0.3f), new Color(0.07f, 0.09f, 0.09f));
            var cyan = new Color(0.3f, 0.9f, 0.95f);
            var steel = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
            Room(s, 8f, 8f, 3.2f, CineKit.Lit(new Color(0.38f, 0.46f, 0.46f), 0f, 0.8f), CineKit.Lit(new Color(0.5f, 0.58f, 0.58f), 0f, 0.4f), CineKit.Lit(new Color(0.22f, 0.26f, 0.27f)));
            CineKit.Box(s, new Vector3(0f, 2.5f, 3.88f), new Vector3(6f, 0.04f, 0.03f), CineKit.Glow(cyan, 3f), shadows: false);
            CineKit.Text3D(s, new Vector3(0f, 2.85f, 3.88f), Vector3.forward, "HSC MEDICAL  //  NEURAL MAINTENANCE", 0.18f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);
            // The maintenance chair, reclined, and the halo that does the wiping.
            CineKit.Pillar(s, Vector3.zero, 0.45f, 0.4f, steel);
            CineKit.Box(s, new Vector3(0f, 0.45f, 0.05f), new Vector3(0.62f, 0.1f, 0.62f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
            CineKit.Box(s, new Vector3(0f, 0.9f, -0.33f), new Vector3(0.62f, 0.85f, 0.1f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f), Quaternion.Euler(-14f, 0f, 0f));
            var hunter = Dad(s, Vector3.zero, 0f, "You");
            Seat(hunter, new Vector3(0f, 0.53f, 0.04f));
            var nurse = CineKit.Person(s, new Vector3(-0.95f, 0f, 0.85f), YawTo(new Vector3(-0.95f, 0f, 0.85f), Vector3.zero), NurseLook(), "Nurse");
            var doc = CineKit.Person(s, new Vector3(1.05f, 0f, 0.95f), YawTo(new Vector3(1.05f, 0f, 0.95f), Vector3.zero), KaliskyLook(), "Dr. Kalisky");
            // The bear, by the chair.
            CineKit.Box(s, new Vector3(0.8f, 0.3f, -0.15f), new Vector3(0.4f, 0.6f, 0.4f), steel);
            var bear = CineKit.TeddyBear(s, new Vector3(0.8f, 0.61f, -0.15f), Quaternion.Euler(0f, -30f, 0f), 0.26f);
            CineKit.SpotAt(s, new Vector3(0.4f, 1.6f, 0.6f), new Vector3(0.8f, 0.72f, -0.15f), new Color(1f, 0.92f, 0.8f), 1.1f, 22f);
            var mon = Monitor(s, new Vector3(-1.7f, 0f, -0.2f), new Vector3(1f, 0f, 0.35f),
                "<b>NEURAL MAINTENANCE // HSC-MED-0001</b>\nSESSION   208\nRECURRING CONTENT   \"BUG\"   <color=#ff5566>PURGE</color>\nPERSONAL EFFECT   TEDDY BEAR   <color=#66ff99>RETAIN</color>\nCOMPLIANCE   97%\nNEXT SESSION   +7 DAYS",
                cyan, false);
            yield return Settle();
            var hh = HeadOf(hunter, P(0f, 1.25f, 0f));
            var nh = HeadOf(nurse, P(-0.95f, 1.6f, 0.85f));
            var kh = HeadOf(doc, P(1.05f, 1.72f, 0.95f));
            LookAt(nurse, hh);
            LookAt(doc, hh);
            LookAt(hunter, P(0f, 2.2f, 3f));
            var halo = GlowRing(s, s.InverseTransformPoint(hh) + new Vector3(0f, 0.4f, 0f), 0.26f, 0.018f, CineKit.Glow(cyan, 1.7f));
            Segment(s, halo.localPosition + new Vector3(0f, 0.02f, 0f), new Vector3(0f, 3.2f, -0.5f), 0.05f, steel);
            var haloLight = CineKit.PointAt(halo, Vector3.zero, cyan, 0.5f, 0.4f);
            // Lights: a clinical top light on the chair, keys on the staff from the camera side.
            CineKit.SpotAt(s, new Vector3(0f, 3.0f, 1.2f), s.InverseTransformPoint(hh), new Color(0.9f, 0.97f, 1f), 1.4f, 40f, true);
            CineKit.SpotAt(s, new Vector3(0.6f, 2.6f, -0.6f), s.InverseTransformPoint(nh), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
            CineKit.SpotAt(s, new Vector3(-0.5f, 2.6f, -0.4f), s.InverseTransformPoint(kh), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
            Also(Beeps(1.1f));

            var m = mon.position + Vector3.up * 1.45f;
            var n = new Vector3(1f, 0f, 0.35f).normalized;
            MonitorShot(6f, mon, n);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            Stamp("● HSC MEDICAL  //  WARD 6  //  SESSION 208", new Color(0.5f, 1f, 0.95f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // session 208
            Close(5f, nh, hh - nh, 0.8f, -0.42f, 32f);
            yield return Line(rec, i++);   // asking about a girl
            SubjectShot(5f, hh, 1.15f, 0.25f);
            _shake = 0.2f;
            yield return Line(rec, i++);   // where is she
            _shake = 0f;
            Close(5f, kh, hh - kh, 0.85f, 0.42f, 32f);
            yield return Line(rec, i++);   // wipe it
            var bp = bear != null ? bear.transform.position + Vector3.up * 0.12f : P(0.8f, 0.75f, -0.15f);
            Shot(5f, bp + new Vector3(-0.15f, 0.35f, 0.75f), bp, bp + new Vector3(-0.1f, 0.25f, 0.55f), bp, 30f, 26f);
            yield return Line(rec, i++);   // and the bear
            var mid = (kh + hh) * 0.5f;
            Shot(6f, P(-0.5f, 2.1f, 3.2f), P(0.1f, 1.3f, 0.3f), P(-0.4f, 2.0f, 2.8f), P(0.1f, 1.3f, 0.3f), 44f, 40f);   // from the front of the chair: all three
            yield return Line(rec, i++);   // calm units work harder
            // The wipe: the halo flares, the screen goes white.
            SubjectShot(4f, hh, 1.05f, 0.15f);
            Also(Ramp(haloLight, haloLight.intensity, haloLight.intensity * 12f, 1.6f));
            yield return Wait(1.0f);
            _flash = 1.3f;
            Sfx(CineKit.Chime, 0.6f);
            if (hunter != null) hunter.HasLookTarget = false;
            yield return Line(rec, i++);   // next session in seven days
            yield return Wait(0.5f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== stalbert-3026: the rally tape

        IEnumerator MemRallyTape(MemoryRecord rec)
        {
            var s = NewSet("mem-rally");
            Stage(new Color(0.016f, 0.016f, 0.03f), new Color(0.03f, 0.03f, 0.05f), 0.022f,
                  new Color(0.2f, 0.19f, 0.26f), new Color(0.11f, 0.1f, 0.13f), new Color(0.03f, 0.03f, 0.04f));
            RallySet(s, out var stalbertHead);
            var amber = new Color(1f, 0.82f, 0.4f, 0.9f);
            Shot(9f, P(-3.2f, 3.0f, -6f), P(0f, 2.6f, 9.5f), P(-2.2f, 3.0f, -3.2f), P(0f, 2.7f, 9.5f), 40f, 36f);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            Stamp("● HELIX NEWS  //  LIVE  //  26.11.3026  21:14", amber);
            int i = 0;
            yield return Line(rec, i++);   // live from Helix Square
            var sh = stalbertHead;
            Shot(9f, sh + new Vector3(0.9f, -0.15f, -2.9f), sh + Vector3.down * 0.12f, sh + new Vector3(0.6f, -0.12f, -2.3f), sh + Vector3.down * 0.1f, 30f, 28f);
            yield return Line(rec, i++);   // a Synth is only a machine
            Shot(9f, sh + new Vector3(-0.45f, -0.05f, -1.5f), sh, sh + new Vector3(-0.3f, -0.04f, -1.15f), sh, 28f, 25f);
            yield return Line(rec, i++);   // born, built, augmented, assembled
            // Over his shoulder: the crowd.
            Shot(8f, P(0.7f, 3.2f, 10.6f), P(0f, 1.7f, 2.5f), P(0.4f, 3.1f, 10.3f), P(0f, 1.6f, 2f), 40f, 36f);
            yield return Line(rec, i++);   // no company will own a mind
            // The sponsor's card, cut in over him.
            _flash = 0.5f;
            s = NewSet("mem-sponsor");
            Stage(new Color(0.78f, 0.84f, 0.88f), new Color(0.8f, 0.85f, 0.9f), 0f,
                  new Color(0.7f, 0.76f, 0.82f), new Color(0.55f, 0.6f, 0.65f), new Color(0.35f, 0.37f, 0.4f));
            CineKit.Box(s, new Vector3(0f, 1.5f, 3f), new Vector3(12f, 6f, 0.2f), CineKit.Lit(new Color(0.88f, 0.9f, 0.93f), 0f, 0.4f));
            CineKit.Text3D(s, new Vector3(0f, 1.85f, 2.88f), Vector3.forward, "HSC", 1.1f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 6f);
            CineKit.Text3D(s, new Vector3(0f, 1.05f, 2.88f), Vector3.forward, "HERE FOR ALL YOUR NEEDS", 0.2f, new Color(0.1f, 0.6f, 0.85f), DeviceFonts.Display, 6f);
            CineKit.Text3D(s, new Vector3(0f, 0.72f, 2.88f), Vector3.forward, "THIS BROADCAST IS BROUGHT TO YOU BY HUMAN SYSTEMS CHECK", 0.08f, new Color(0.3f, 0.35f, 0.42f), DeviceFonts.Display, 6f);
            CineKit.PointAt(s, new Vector3(0f, 2f, 0.5f), Color.white, 1.2f, 2.6f);
            Shot(6f, P(0f, 1.5f, -0.6f), P(0f, 1.5f, 3f), P(0f, 1.5f, -0.2f), P(0f, 1.5f, 3f), 40f, 38f);
            Stamp("■ SPONSOR", new Color(0.1f, 0.4f, 0.6f, 0.9f));
            yield return Line(rec, i++);   // brought to you by HSC
            // The unknown caller, over the one copy that kept its last minute.
            _flash = 0.4f;
            s = NewSet("mem-copy");
            Stage(new Color(0.02f, 0.012f, 0.03f), new Color(0.02f, 0.01f, 0.03f), 0f,
                  new Color(0.08f, 0.06f, 0.1f), new Color(0.05f, 0.04f, 0.06f), new Color(0.01f, 0.01f, 0.01f));
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(8f, 0.2f, 8f), CineKit.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.7f), shadows: false);
            var violet = new Color(0.78f, 0.6f, 1f);
            var copy = Monitor(s, new Vector3(0f, 0f, 1.6f), Vector3.back,
                "<b>STALBERT 3026 // HSC BROADCAST ARCHIVE</b>\nCOPIES ON FILE   4,112\nRUNNING TIME   41:07  <color=#ff5566>(EDITED)</color>\n\n<b>THIS COPY</b>\nRUNNING TIME   42:16   <color=#c39bff>UNEDITED</color>\nSOURCE   UNKNOWN",
                violet, true);
            CineKit.PointAt(s, new Vector3(0f, 1.6f, 0.9f), violet, 0.5f, 0.9f);
            var cm = copy.position + Vector3.up * 1.45f;
            MonitorShot(9f, copy, Vector3.back);
            Stamp("● SIGNAL // UNKNOWN", new Color(0.8f, 0.65f, 1f, 0.9f));
            yield return Line(rec, i++);   // not this one
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== birthday: buttons for eyes

        IEnumerator MemBirthday(MemoryRecord rec)
        {
            var h = HomeSet("mem-birthday", false);
            var s = h.s;
            var dad = HumanDad(s, new Vector3(-1.55f, 0f, 2.45f), 180f);
            Seat(dad, new Vector3(-1.55f, 0.52f, 2.45f));
            var girl = Girl(s, new Vector3(-0.8f, 0f, 2.42f), 180f, true);
            Seat(girl, new Vector3(-0.8f, 0.52f, 2.42f));
            // The bear in his hands, the buttons and the sewing tin on the table, her cake.
            var bear = CineKit.TeddyBear(s, new Vector3(-1.3f, 0.66f, 2.08f), Quaternion.Euler(-15f, 200f, 0f), 0.24f);
            CineKit.Pillar(s, new Vector3(-1.5f, 0.445f, 1.55f), 0.16f, 0.05f, CineKit.Lit(new Color(0.55f, 0.6f, 0.65f), 0.8f, 0.6f));
            for (int k = 0; k < 2; k++)
                CineKit.Pillar(s, new Vector3(-1.38f + k * 0.05f, 0.447f, 1.7f), 0.03f, 0.008f, CineKit.Lit(new Color(0.04f, 0.04f, 0.04f), 0.3f, 0.8f), false);
            var cake = new GameObject("Cake").transform;
            cake.SetParent(s, false);
            cake.localPosition = new Vector3(-0.98f, 0.445f, 1.6f);
            CineKit.Pillar(cake, Vector3.zero, 0.26f, 0.11f, CineKit.Lit(new Color(0.95f, 0.88f, 0.78f), 0f, 0.3f));
            CineKit.Pillar(cake, new Vector3(0f, 0.11f, 0f), 0.265f, 0.02f, CineKit.Lit(new Color(1f, 0.55f, 0.72f), 0f, 0.5f));
            var flames = new GameObject("Flames");
            flames.transform.SetParent(cake, false);
            var flame = CineKit.Glow(new Color(1f, 0.7f, 0.3f), 4f);
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI * 2f / 7f;
                var c = new Vector3(Mathf.Cos(a) * 0.08f, 0.13f, Mathf.Sin(a) * 0.08f);
                CineKit.Pillar(cake, c, 0.008f, 0.06f, CineKit.Lit(new Color(0.4f, 0.7f, 1f)), false);
                var fl = CineKit.Ball(flames.transform, c + new Vector3(0f, 0.075f, 0f), 0.016f, flame);
                fl.transform.localScale = new Vector3(0.012f, 0.026f, 0.012f);
            }
            var candle = CineKit.PointAt(flames.transform, new Vector3(0f, 0.25f, 0f), new Color(1f, 0.65f, 0.3f), 0.9f, 0.6f);
            var fk = candle.gameObject.AddComponent<CineKit.Flicker>();
            fk.light = candle;
            fk.baseIntensity = candle.intensity;
            fk.amount = 0.25f;
            yield return Settle();
            var dh = HeadOf(dad, P(-1.55f, 1.2f, 2.45f));
            var gh = HeadOf(girl, P(-0.8f, 1.0f, 2.42f));
            var bp = bear != null ? bear.transform.position + Vector3.up * 0.1f : P(-1.3f, 0.75f, 2.08f);
            LookAt(dad, bp);
            LookAt(girl, bp);
            // Keys from the camera side (the lamp is behind them).
            CineKit.SpotAt(s, new Vector3(-0.6f, 2.3f, 0.6f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.82f, 0.64f), 1.3f, 50f, true);
            CineKit.PointAt(s, new Vector3(-1.1f, 0.9f, 1.75f), new Color(1f, 0.7f, 0.42f), 0.35f, 0.8f);   // the candles from below

            Shot(9f, P(-1.15f, 1.35f, -0.4f), P(-1.15f, 0.85f, 2.2f), P(-1.15f, 1.3f, 0.1f), P(-1.15f, 0.85f, 2.2f), 40f, 36f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● HOME VIDEO  //  HER 7TH BIRTHDAY", new Color(1f, 0.85f, 0.6f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // Teddy lost his eyes
            Shot(6f, bp + new Vector3(0.3f, 0.35f, -0.85f), bp, bp + new Vector3(0.22f, 0.28f, -0.68f), bp, 32f, 29f);
            yield return Line(rec, i++);   // buttons, hold still
            LookAt(girl, dh);
            Close(5f, gh, Vector3.back, 1.0f, 0.2f, 28f);
            yield return Line(rec, i++);   // buttons for eyes
            LookAt(dad, gh);
            Close(6f, dh, Vector3.back, 1.1f, -0.25f, 28f);
            yield return Line(rec, i++);   // happy birthday, bug
            Close(5f, gh, Vector3.back, 0.95f, 0.15f, 26f);
            yield return Line(rec, i++);   // next birthday too
            var two = (dh + gh) * 0.5f;
            Shot(6f, two + new Vector3(0.3f, 0.15f, -2.1f), two + Vector3.up * 0.05f, two + new Vector3(0.2f, 0.12f, -1.8f), two + Vector3.up * 0.05f, 36f, 33f);
            yield return Line(rec, i++);   // make a wish
            // She blows out the candles.
            var cp = cake.position + Vector3.up * 0.15f;
            LookAt(girl, cp);
            Shot(3f, cp + new Vector3(0.1f, 0.25f, -0.6f), cp, cp + new Vector3(0.08f, 0.2f, -0.5f), cp, 30f, 28f);
            yield return Wait(1.4f);
            flames.SetActive(false);
            yield return Wait(0.8f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== free-synth: the pirate signal

        IEnumerator MemFreeSynth(MemoryRecord rec)
        {
            var s = NewSet("mem-signal");
            var violet = new Color(0.78f, 0.6f, 1f);
            Stage(new Color(0.04f, 0.03f, 0.07f), new Color(0.05f, 0.04f, 0.08f), 0.012f,
                  new Color(0.22f, 0.19f, 0.3f), new Color(0.13f, 0.11f, 0.17f), new Color(0.04f, 0.035f, 0.05f));
            var roof = CineKit.Lit(new Color(0.16f, 0.16f, 0.17f), 0.1f, 0.85f);
            // The city's glow on the clouds, behind the skyline (so the mast and the roofs stand out against it).
            CineKit.Panel(s, new Vector3(0f, 8f, 75f), new Vector2(220f, 40f), Vector3.back, CineKit.Glow(new Color(0.22f, 0.1f, 0.3f), 1f));
            CineKit.SpotAt(s, new Vector3(3f, 7f, -5f), new Vector3(0f, 3.5f, 2.5f), new Color(0.6f, 0.65f, 0.9f), 0.9f, 45f, true);   // the moon
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(16f, 0.2f, 16f), roof, shadows: false);
            var steel = CineKit.Lit(new Color(0.25f, 0.26f, 0.28f), 0.8f, 0.5f);
            // A parapet, the Subs' roofs and the city beyond.
            CineKit.Box(s, new Vector3(0f, 0.5f, 8f), new Vector3(16f, 1f, 0.3f), roof);
            var rng = new System.Random(77);
            var win = CineKit.Glow(new Color(1f, 0.8f, 0.55f), 1.6f);
            for (int k = 0; k < 26; k++)
            {
                float x = -40f + k * 3.2f + (float)rng.NextDouble() * 2f, z = 20f + (float)rng.NextDouble() * 30f;
                float hgt = 4f + (float)rng.NextDouble() * (k % 5 == 0 ? 30f : 8f);
                CineKit.Box(s, new Vector3(x, hgt * 0.5f - 6f, z), new Vector3(2.6f, hgt, 2.6f), CineKit.Lit(new Color(0.03f, 0.03f, 0.04f)), shadows: false);
                for (int w = 0; w < 3; w++)
                    if (rng.NextDouble() < 0.6)
                        CineKit.Box(s, new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 1.8f, -6f + (float)rng.NextDouble() * hgt, z - 1.31f), new Vector3(0.4f, 0.3f, 0.02f), win, shadows: false);
            }
            // The transmitter: a lattice mast with a blinking red light, a dish, and the box it all runs from.
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Segment(s, new Vector3(Mathf.Cos(a) * 0.6f, 0f, 2.5f + Mathf.Sin(a) * 0.6f), new Vector3(Mathf.Cos(a) * 0.08f, 9f, 2.5f + Mathf.Sin(a) * 0.08f), 0.06f, steel);
            }
            for (int k = 1; k < 9; k++)
                CineKit.Box(s, new Vector3(0f, k * 1f, 2.5f), new Vector3(1.2f - k * 0.12f, 0.04f, 0.04f), steel);
            var bulb = CineKit.Ball(s, new Vector3(0f, 9.1f, 2.5f), 0.18f, CineKit.Glow(new Color(1f, 0.1f, 0.1f), 6f));
            var red = CineKit.PointAt(s, new Vector3(0f, 9.1f, 2.5f), new Color(1f, 0.1f, 0.1f), 0.6f, 2f);
            var bl = bulb.AddComponent<Blink>();
            bl.light = red;
            bl.bulb = null;
            CineKit.Box(s, new Vector3(1.4f, 0.6f, 2.2f), new Vector3(1f, 1.2f, 0.7f), steel);
            CineKit.Box(s, new Vector3(1.4f, 0.8f, 1.84f), new Vector3(0.7f, 0.4f, 0.02f), CineKit.Glow(violet * 0.35f, 1f), shadows: false);
            CineKit.Text3D(s, new Vector3(1.4f, 0.8f, 1.82f), Vector3.forward, "77.7  ON AIR", 0.08f, Color.white, DeviceFonts.Display, 0.7f);
            // The voice, as a hologram over the projector: a figure no one can identify.
            CineKit.Pillar(s, new Vector3(-0.9f, 0f, 1.2f), 0.5f, 0.12f, steel);
            CineKit.Pillar(s, new Vector3(-0.9f, 0.12f, 1.2f), 0.42f, 0.01f, CineKit.Glow(violet, 3f), false);
            var ghost = CineKit.Person(s, new Vector3(-0.9f, 0.13f, 1.2f), 180f, new HumanLook
            {
                build = HumanBuild.Male, outfit = Outfit.Hoodie, hairStyle = 2, skin = Color.white, hair = Color.white, top = Color.white, bottom = Color.white, shoes = Color.white,
            }, "Unknown Caller");
            Holo(ghost, violet, 0.55f);
            var ghostLight = CineKit.PointAt(s, new Vector3(-0.9f, 1.2f, 0.6f), violet, 0.6f, 0.8f);
            CineKit.Text3D(s, new Vector3(-0.9f, 2.35f, 1.2f), Vector3.forward, "FREE SYNTH SIGNAL", 0.16f, violet, DeviceFonts.Heavy, 3f);
            CineKit.SpotAt(s, new Vector3(-4f, 6f, -4f), new Vector3(0f, 1f, 2f), new Color(0.4f, 0.45f, 0.7f), 0.35f, 50f, true);
            yield return Settle();
            var gh = HeadOf(ghost, P(-0.9f, 1.75f, 1.2f));

            Shot(9f, P(3.4f, 1.5f, -3.4f), P(-0.2f, 2.6f, 2.0f), P(2.6f, 1.6f, -2.5f), P(-0.3f, 2.9f, 2.0f), 46f, 42f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● 77.7 FM  //  UNLICENSED", new Color(0.85f, 0.7f, 1f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // you are not property
            Shot(8f, P(-0.2f, 1.6f, -1.6f), gh + Vector3.down * 0.4f, P(-0.4f, 1.6f, -1.1f), gh + Vector3.down * 0.3f, 36f, 32f);
            yield return Line(rec, i++);   // strips them for parts
            Close(6f, gh, Vector3.back, 1.1f, 0.25f, 28f);
            yield return Line(rec, i++);   // hunters on their leash
            // HSC jams it: red, noise, the figure breaks up.
            _flash = 0.5f;
            _shake = 0.5f;
            Show(ghost, false);
            ghostLight.color = new Color(1f, 0.2f, 0.25f);
            Stamp("■ HSC  //  FREQUENCY BLOCKED", new Color(1f, 0.35f, 0.4f, 0.9f));
            Shot(5f, P(2.4f, 1.4f, -1.4f), P(0.6f, 2.4f, 2.2f), P(2.2f, 1.4f, -1.0f), P(0.6f, 2.6f, 2.2f), 44f, 42f);   // the mast, red
            yield return Line(rec, i++);   // unlicensed
            _shake = 0f;
            Show(ghost, true);
            ghostLight.color = violet;
            Stamp("● 77.7 FM  //  UNLICENSED", new Color(0.85f, 0.7f, 1f, 0.85f));
            Close(6f, gh, Vector3.back, 1.25f, -0.3f, 30f);
            yield return Line(rec, i++);   // we bring theirs down
            _flash = 0.6f;
            Show(ghost, false);
            if (red != null) red.enabled = false;
            Stamp("SIGNAL LOST", new Color(0.7f, 0.7f, 0.75f, 0.8f));
            Shot(6f, P(2.6f, 1.5f, -2.5f), P(-0.2f, 2.8f, 2.0f), P(3.4f, 1.5f, -3.4f), P(-0.2f, 2.6f, 2.0f), 42f, 46f);
            yield return Line(rec, i++);   // signal lost
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== the-bill: HSC Medical Billing

        IEnumerator MemTheBill(MemoryRecord rec)
        {
            var s = NewSet("mem-bill");
            Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.085f, 0.09f), 0.015f,
                  new Color(0.34f, 0.35f, 0.38f), new Color(0.22f, 0.22f, 0.24f), new Color(0.07f, 0.07f, 0.08f));
            Room(s, 9f, 9f, 3.4f, CineKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0f, 0.85f), CineKit.Lit(new Color(0.72f, 0.74f, 0.77f), 0f, 0.35f), CineKit.Lit(new Color(0.6f, 0.62f, 0.65f)));
            for (int k = -1; k <= 1; k++)
                CineKit.Box(s, new Vector3(k * 2.5f, 3.38f, 0f), new Vector3(0.3f, 0.03f, 7f), CineKit.Glow(new Color(0.92f, 0.96f, 1f), 2f), shadows: false);
            CineKit.Text3D(s, new Vector3(0f, 2.9f, 4.38f), Vector3.forward, "HSC MEDICAL BILLING", 0.3f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 8f);
            // The desk, the Collector behind it, you in front.
            var desk = CineKit.Lit(new Color(0.85f, 0.86f, 0.88f), 0.1f, 0.6f);
            CineKit.Box(s, new Vector3(0f, 0.74f, 1.2f), new Vector3(2.2f, 0.06f, 0.9f), desk);
            CineKit.Box(s, new Vector3(0f, 0.37f, 1.55f), new Vector3(2.1f, 0.72f, 0.1f), desk);
            var colPos = new Vector3(0.2f, 0f, 2.1f);
            var heroPos = new Vector3(-0.15f, 0f, 0.05f);
            var col = CineKit.Person(s, colPos, YawTo(colPos, heroPos), CollectorLook(), "The Collector");
            var hero = Dad(s, heroPos, YawTo(heroPos, colPos), "You");
            // The invoice, a red hologram over the desk, filling in line by line.
            var red = new Color(1f, 0.25f, 0.3f);
            var inv = new GameObject("Invoice").transform;
            inv.SetParent(s, false);
            inv.localPosition = new Vector3(-1.9f, 1.75f, 1.6f);
            inv.localRotation = Quaternion.Euler(0f, -35f, 0f);
            CineKit.Panel(inv, new Vector3(0f, 0f, 0.01f), new Vector2(1.6f, 1.5f), Vector3.back, CineKit.Holo(red, 0.7f));
            CineKit.Text3D(inv, new Vector3(0f, 0.6f, 0f), Vector3.forward, "INVOICE  //  HSC-MED-0001", 0.08f, Color.white, DeviceFonts.Display, 1.5f);
            var items = new[]
            {
                "RECONSTRUCTION ........ 61,000,000", "NEURAL LATTICE ........ 22,000,000", "OCULAR IMPLANTS ......... 9,000,000",
                "WEEKLY MAINTENANCE ...... 8,000,000", "<b>TOTAL ............... 100,000,000</b>",
            };
            var lines = new GameObject[items.Length];
            for (int k = 0; k < items.Length; k++)
            {
                lines[k] = CineKit.Text3D(inv, new Vector3(0f, 0.38f - k * 0.17f, 0f), Vector3.forward, items[k], 0.055f, k == items.Length - 1 ? new Color(1f, 0.6f, 0.62f) : new Color(1f, 0.88f, 0.9f), DeviceFonts.Display, 1.45f, TextAnchor.MiddleLeft).gameObject;
                lines[k].SetActive(false);
            }
            CineKit.PointAt(s, new Vector3(-1.6f, 1.7f, 1.2f), red, 0.5f, 1.2f);
            // The forged card (the forger's file) on the corner of the desk.
            var card = new GameObject("Card").transform;
            card.SetParent(s, false);
            card.localPosition = new Vector3(0.75f, 0.775f, 0.95f);
            card.localRotation = Quaternion.Euler(90f, 20f, 0f);
            CineKit.Box(card, Vector3.zero, new Vector3(0.086f, 0.054f, 0.002f), CineKit.Lit(new Color(0.85f, 0.9f, 0.95f), 0.2f, 0.8f), shadows: false);
            // Text3D sizes come in whole centimetres: the print on a card this small goes on a 0.6-scale holder.
            var print = new GameObject("Print").transform;
            print.SetParent(card, false);
            print.localPosition = new Vector3(0f, 0f, -0.0015f);
            print.localScale = Vector3.one * 0.6f;
            CineKit.Text3D(print, new Vector3(0f, 0.016f, 0f), Vector3.forward, "HELIX MEDICAL CARD", 0.01f, new Color(0.1f, 0.4f, 0.6f), DeviceFonts.Display, 0.14f);
            CineKit.Text3D(print, new Vector3(0f, -0.022f, 0f), Vector3.forward, "200 CR", 0.02f, new Color(0.15f, 0.15f, 0.2f), DeviceFonts.Heavy, 0.14f);
            yield return Settle();
            var ch = HeadOf(col, P(colPos.x, 1.84f, colPos.z));
            var hh = HeadOf(hero, P(heroPos.x, 1.75f, heroPos.z));
            LookAt(col, hh);
            LookAt(hero, ch);
            var d = ch - hh;
            d.y = 0f;
            d.Normalize();
            CineKit.SpotAt(s, s.InverseTransformPoint(ch) + new Vector3(-1.2f, 1.2f, -1.6f), s.InverseTransformPoint(ch), new Color(0.95f, 0.95f, 1f), 1.4f, 30f, true);
            CineKit.SpotAt(s, s.InverseTransformPoint(hh) + new Vector3(1.1f, 1.0f, 1.6f), s.InverseTransformPoint(hh), new Color(0.95f, 0.95f, 1f), 1.2f, 30f);
            var cardPos = card.position;
            CineKit.SpotAt(s, new Vector3(0.55f, 1.7f, 0.5f), new Vector3(0.75f, 0.78f, 0.95f), new Color(1f, 0.97f, 0.9f), 0.7f, 26f);

            var ip = inv.position;
            var inN = inv.rotation * Vector3.back;
            Shot(8f, ip + inN * 2.7f + Vector3.up * 0.05f, ip, ip + inN * 2.3f, ip, 42f, 40f);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            Stamp("● HSC MEDICAL BILLING  //  CASE 0001", new Color(1f, 0.6f, 0.62f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // itemised invoice
            Also(Reveal(lines, 0.9f));
            yield return Line(rec, i++);   // the items
            yield return Wait(0.4f);
            var overHero = hh - d * 0.8f + Vector3.Cross(Vector3.up, d) * 0.4f + Vector3.up * 0.08f;
            Shot(7f, overHero, ch, overHero + d * 0.2f, ch, 32f, 29f);
            yield return Line(rec, i++);   // like your memory
            Close(5f, hh, d, 1.2f, -0.3f, 30f);
            yield return Line(rec, i++);   // I never signed anything
            Close(6f, ch, -d, 1.25f, 0.3f, 28f);
            yield return Line(rec, i++);   // until the balance reads zero
            Shot(7f, cardPos + new Vector3(-0.04f, 0.26f, -0.16f), cardPos, cardPos + new Vector3(-0.03f, 0.2f, -0.12f), cardPos, 30f, 27f);
            Stamp("● EVIDENCE  //  FORGER'S FILE", new Color(1f, 0.9f, 0.7f, 0.85f));
            yield return Line(rec, i++);   // two hundred credits
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        IEnumerator Reveal(GameObject[] items, float every)
        {
            foreach (var go in items)
            {
                if (go != null) go.SetActive(true);
                Sfx(CineKit.Beep, 0.2f);
                for (float t = 0f; t < every; t += Time.unscaledDeltaTime) yield return null;
            }
        }

        // ================================================================== home: above the laundromat

        IEnumerator MemHome(MemoryRecord rec)
        {
            var h = HomeSet("mem-flat", false);
            var s = h.s;
            // The two of you at the window: her on a chair so she can see out, you beside her. Night: the window and the
            // laundromat's sign light the room (the lamp is put away).
            if (h.lampPole != null) h.lampPole.SetActive(false);
            if (h.lampShade != null) h.lampShade.SetActive(false);
            if (h.lamp != null) h.lamp.enabled = false;
            var chairWood = CineKit.Lit(new Color(0.22f, 0.13f, 0.08f), 0f, 0.4f);
            CineKit.Box(s, new Vector3(0.35f, 0.45f, 2.95f), new Vector3(0.42f, 0.04f, 0.42f), chairWood);
            for (int k = 0; k < 4; k++)
                CineKit.Box(s, new Vector3(0.35f + (k % 2 == 0 ? -0.18f : 0.18f), 0.22f, 2.95f + (k < 2 ? -0.18f : 0.18f)), new Vector3(0.04f, 0.44f, 0.04f), chairWood);
            var dad = HumanDad(s, new Vector3(1.2f, 0f, 2.9f), -8f);
            var girl = Girl(s, new Vector3(0.35f, 0.47f, 2.95f), 10f, true);
            yield return Settle();
            var dh = HeadOf(dad, P(1.2f, 1.75f, 2.9f));
            var gh = HeadOf(girl, P(0.35f, 1.6f, 2.95f));
            var outside = P(0.8f, 1.4f, 6f);
            LookAt(dad, outside);
            LookAt(girl, outside);
            // The window's blue and the sign's pink on their faces; a little warm fill from the kitchen.
            CineKit.PointAt(s, new Vector3(0.8f, 1.6f, 3.3f), new Color(0.45f, 0.6f, 1f), 0.7f, 0.7f);
            CineKit.SpotAt(s, new Vector3(2.4f, 2.2f, 0.6f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.8f, 0.6f), 0.5f, 40f);

            var both = (dh + gh) * 0.5f;
            Shot(10f, P(-0.4f, 1.6f, 0.3f), both + new Vector3(0f, 0.05f, 0.6f), P(-0.1f, 1.58f, 0.8f), both + new Vector3(0f, 0.05f, 0.6f), 40f, 36f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● HOME CAM  //  FLAT 4B", new Color(1f, 0.85f, 0.65f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // the washing machines are singing
            // From the window, looking back in at you: your face in the window light.
            Close(6f, dh, Vector3.forward, 0.5f, -0.12f, 42f);
            yield return Line(rec, i++);   // I grew up listening to that
            Close(5f, gh, Vector3.forward, 0.44f, 0.1f, 42f);
            yield return Line(rec, i++);   // forever?
            Close(6f, dh, Vector3.forward, 0.5f, 0.1f, 40f);
            yield return Line(rec, i++);   // a window that looks at the sky
            // From behind: the two of them dark against the window, the rain and the sign.
            Shot(7f, both + new Vector3(0.15f, -0.2f, -1.7f), both + new Vector3(0f, 0.15f, 0.6f), both + new Vector3(0.1f, -0.18f, -1.45f), both + new Vector3(0f, 0.15f, 0.6f), 44f, 41f);
            yield return Line(rec, i++);   // it has us in it
            LookAt(dad, gh);
            LookAt(girl, dh);
            // They turn to each other: over her shoulder onto him.
            var dEye = dh + Vector3.up * 0.08f;
            Shot(6f, gh + new Vector3(-0.35f, 0.14f, -0.45f), dEye, gh + new Vector3(-0.3f, 0.13f, -0.38f), dEye, 40f, 37f);
            yield return Line(rec, i++);   // me too
            yield return FadeBlack(1f, 1f);
            // Years later: the same room, empty, the lease notice on the door.
            Show(dad, false);
            Show(girl, false);
            if (h.lamp != null) h.lamp.enabled = false;
            var notice = new GameObject("Notice").transform;
            notice.SetParent(s, false);
            notice.localPosition = new Vector3(-1.2f, 1.5f, -3.49f);
            CineKit.Panel(notice, Vector3.zero, new Vector2(0.6f, 0.4f), Vector3.forward, CineKit.Lit(new Color(0.85f, 0.85f, 0.82f)));
            CineKit.Text3D(notice, new Vector3(0f, 0f, 0.002f), Vector3.back, "HSC  //  LEASE TERMINATED\nTENANTS DECEASED\nCONTENTS CLAIMED", 0.05f, new Color(0.7f, 0.1f, 0.12f), DeviceFonts.Display, 0.56f, TextAnchor.MiddleCenter, 3);
            CineKit.SpotAt(s, new Vector3(-1.2f, 2.6f, -2.2f), new Vector3(-1.2f, 1.5f, -3.45f), new Color(0.8f, 0.85f, 1f), 1.0f, 30f);
            Stamp("● HOME CAM  //  FLAT 4B  //  LAST RECORDING", new Color(0.8f, 0.82f, 0.85f, 0.8f));
            var np = notice.position;
            Shot(8f, np + new Vector3(0.3f, 0.05f, 1.8f), np, np + new Vector3(0.2f, 0.02f, 1.4f), np, 36f, 33f);
            yield return FadeBlack(0f, 1.0f);
            yield return Line(rec, i++);   // lease terminated
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== decommissioned: the war frame's black box

        IEnumerator MemDecommissioned(MemoryRecord rec)
        {
            var s = NewSet("mem-scrap");
            Stage(new Color(0.05f, 0.038f, 0.03f), new Color(0.08f, 0.055f, 0.04f), 0.02f,
                  new Color(0.36f, 0.29f, 0.24f), new Color(0.22f, 0.17f, 0.13f), new Color(0.07f, 0.055f, 0.045f));
            var rust = CineKit.Lit(new Color(0.28f, 0.16f, 0.1f), 0.6f, 0.3f);
            var steel = CineKit.Lit(new Color(0.3f, 0.3f, 0.32f), 0.8f, 0.45f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 30f), CineKit.Lit(new Color(0.08f, 0.07f, 0.06f), 0f, 0.4f), shadows: false);
            // Scrap heaps all round.
            var rng = new System.Random(9);
            for (int k = 0; k < 70; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 5f + (float)rng.NextDouble() * 7f;
                var size = new Vector3(0.4f + (float)rng.NextDouble() * 1.8f, 0.3f + (float)rng.NextDouble() * 1.4f, 0.4f + (float)rng.NextDouble() * 1.8f);
                CineKit.Box(s, new Vector3(Mathf.Cos(a) * r, size.y * 0.35f, 2f + Mathf.Sin(a) * r), size, rng.NextDouble() < 0.5 ? rust : steel,
                    Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 50f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 50f));
            }
            // The gantry, and the frame hanging in it.
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(side * 1.6f, 2.2f, 2f), new Vector3(0.25f, 4.4f, 0.25f), steel);
            CineKit.Box(s, new Vector3(0f, 4.4f, 2f), new Vector3(3.5f, 0.3f, 0.3f), steel);
            CineKit.Text3D(s, new Vector3(0f, 4.4f, 1.84f), Vector3.forward, "HSC DECOMMISSIONING  //  BAY 3", 0.13f, new Color(1f, 0.75f, 0.35f), DeviceFonts.Display, 3.2f);
            BountyRig frame = null;
            var fdef = BountyManager.Find("mordred");
            var holder = new GameObject("RJ-7").transform;
            holder.SetParent(s, false);
            holder.localPosition = new Vector3(0f, 0f, 2f);
            holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (fdef != null && fdef.model != null)
            {
                frame = Characters.CharacterModels.Spawn(fdef.model, fdef.modelYaw, holder, 0.6f, 2.7f);
                if (frame != null) frame.AlwaysPose = true;
                foreach (var l in holder.GetComponentsInChildren<Light>(true)) l.enabled = false;
            }
            else frame = CineKit.Person(s, new Vector3(0f, 0f, 2f), 180f, FrameLook(0), "RJ-7", 1.4f);
            for (int side = -1; side <= 1; side += 2)
                Segment(s, new Vector3(side * 0.35f, 4.25f, 2f), new Vector3(side * 0.3f, 2.4f, 2.05f), 0.03f, steel);
            // The technicians and their cutters, sparks at the shoulder.
            var t1Pos = new Vector3(-1.1f, 0f, 1.1f);
            var t2Pos = new Vector3(1.2f, 0f, 0.9f);
            var tech1 = CineKit.Person(s, t1Pos, YawTo(t1Pos, new Vector3(0f, 0f, 2f)), TechLook(23), "Technician");
            var tech2 = CineKit.Person(s, t2Pos, YawTo(t2Pos, new Vector3(0f, 0f, 2f)), TechLook(29), "Technician 2");
            var sparkPos = new Vector3(-0.55f, 2.0f, 1.8f);
            var sparks = CineKit.PointAt(s, sparkPos, new Color(1f, 0.75f, 0.4f), 0.6f, 1f);
            sparks.gameObject.AddComponent<Spark>().light = sparks;
            CineKit.Ball(s, sparkPos, 0.05f, CineKit.Glow(new Color(1f, 0.85f, 0.5f), 8f));
            // Work lights.
            CineKit.SpotAt(s, new Vector3(0f, 4.2f, -1.5f), new Vector3(0f, 2f, 2f), new Color(1f, 0.85f, 0.65f), 2.4f, 45f, true);
            CineKit.SpotAt(s, new Vector3(-2.4f, 2.6f, -2.2f), new Vector3(0f, 1.8f, 2f), new Color(1f, 0.9f, 0.75f), 1.6f, 40f);   // a work lamp on a stand
            CineKit.SpotAt(s, new Vector3(3f, 3f, -1f), new Vector3(0f, 1.5f, 1f), new Color(0.6f, 0.7f, 0.9f), 1.0f, 50f);
            CineKit.SpotAt(s, new Vector3(0f, 3.5f, 5f), new Vector3(0f, 2f, 2f), new Color(0.55f, 0.65f, 0.9f), 1.4f, 45f);   // a rim from behind
            CineKit.PointAt(s, new Vector3(-1.2f, 2.4f, -0.2f), new Color(1f, 0.85f, 0.7f), 0.5f, 2.5f);   // on the technicians' faces
            CineKit.Pillar(s, new Vector3(-2.4f, 0f, -2.2f), 0.05f, 2.6f, CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.6f, 0.4f));
            var mon = Monitor(s, new Vector3(2.3f, 0f, 0.3f), new Vector3(-0.6f, 0f, -0.8f),
                "<b>HSC PARTS LEDGER</b>\nSOURCE   WAR FRAME RJ-7\nPART   LEFT ARM   <color=#66ff99>RECONDITIONED</color>\nPART   OPTICS   <color=#66ff99>RECONDITIONED</color>\n\nCURRENT OWNER   <color=#ffcc55>HSC-MED-0001</color>",
                new Color(1f, 0.75f, 0.4f), false);
            yield return Settle();
            var fh = frame != null && frame.Head != null ? frame.Head.position : P(0f, 2.55f, 2f);
            var t1h = HeadOf(tech1, P(t1Pos.x, 1.7f, t1Pos.z));
            LookAt(tech1, P(sparkPos.x, sparkPos.y, sparkPos.z));
            LookAt(tech2, fh);
            LookAt(frame, P(0f, 1.8f, -2f));
            var eye = CineKit.PointAt(s, s.InverseTransformPoint(fh) + new Vector3(0f, 0f, -0.25f), new Color(1f, 0.35f, 0.15f), 0.8f, 0.4f);

            Shot(10f, P(-2.6f, 1.3f, -3.4f), P(0f, 2.1f, 2f), P(-1.8f, 1.5f, -2.4f), P(0f, 2.2f, 2f), 42f, 38f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● BLACK BOX  //  RJ-7  //  FINAL ENTRY", new Color(1f, 0.75f, 0.45f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // begin decommissioning
            Close(7f, fh, Vector3.back, 1.6f, 0.4f, 32f);
            yield return Line(rec, i++);   // nine days
            LookAt(tech1, fh);   // he says it to the frame's face
            Close(5f, t1h, fh - t1h, 0.8f, 0.22f, 34f);
            yield return Line(rec, i++);   // strip the arms
            LookAt(tech1, P(sparkPos.x, sparkPos.y, sparkPos.z));
            if (eye != null) eye.intensity *= 1.6f;
            Close(5f, fh, Vector3.back, 1.25f, -0.3f, 28f);
            yield return Line(rec, i++);   // who gets my arms
            Shot(6f, P(0.2f, 1.6f, -1.6f), P(-0.4f, 1.7f, 1.6f), P(0.1f, 1.6f, -1.1f), P(-0.4f, 1.7f, 1.6f), 36f, 32f);
            yield return Line(rec, i++);   // some crash victim
            var m = mon.position + Vector3.up * 1.45f;
            var n = new Vector3(-0.6f, 0f, -0.8f).normalized;
            MonitorShot(6f, mon, n);
            yield return Line(rec, i++);   // current owner
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== hunter-0417: a hunter like you

        IEnumerator MemHunter0417(MemoryRecord rec)
        {
            var s = NewSet("mem-clinic");
            Stage(new Color(0.02f, 0.025f, 0.02f), new Color(0.04f, 0.05f, 0.04f), 0.03f,
                  new Color(0.18f, 0.2f, 0.17f), new Color(0.11f, 0.12f, 0.1f), new Color(0.03f, 0.035f, 0.03f));
            var sand = new Color(0.95f, 0.85f, 0.55f);
            Room(s, 6f, 6f, 2.7f, CineKit.Lit(new Color(0.16f, 0.17f, 0.15f), 0f, 0.6f), CineKit.Lit(new Color(0.3f, 0.32f, 0.27f), 0f, 0.2f), CineKit.Lit(new Color(0.15f, 0.16f, 0.14f)));
            // A back-room clinic: a stained chair, a tray of tools, a body under a sheet.
            var grime = CineKit.Lit(new Color(0.3f, 0.28f, 0.22f), 0.3f, 0.3f);
            CineKit.Box(s, new Vector3(-1.2f, 0.45f, 1.4f), new Vector3(0.8f, 0.9f, 2f), grime);
            CineKit.Box(s, new Vector3(-1.2f, 1.0f, 1.4f), new Vector3(0.7f, 0.2f, 1.85f), CineKit.Lit(new Color(0.62f, 0.62f, 0.58f), 0f, 0.1f));   // the sheet over him
            CineKit.Ball(s, new Vector3(-1.2f, 1.08f, 2.2f), 0.24f, CineKit.Lit(new Color(0.62f, 0.62f, 0.58f), 0f, 0.1f));
            CineKit.Box(s, new Vector3(0.9f, 0.8f, 1.9f), new Vector3(0.6f, 0.04f, 0.4f), CineKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.8f, 0.6f));
            CineKit.Pillar(s, new Vector3(0.9f, 0f, 1.9f), 0.05f, 0.8f, grime);
            var lamp = CineKit.PointAt(s, new Vector3(0f, 2.4f, 1f), new Color(0.75f, 0.9f, 0.7f), 0.7f, 1.8f, true);
            var fl = lamp.gameObject.AddComponent<CineKit.Flicker>();
            fl.light = lamp;
            fl.baseIntensity = lamp.intensity;
            fl.amount = 0.3f;
            fl.speed = 12f;
            CineKit.Box(s, new Vector3(0f, 2.62f, 1f), new Vector3(1.2f, 0.04f, 0.12f), CineKit.Glow(new Color(0.75f, 0.9f, 0.7f), 2f), shadows: false);
            // His chip in a reader on the floor, and him, replayed over it, sitting on a crate.
            CineKit.Box(s, new Vector3(0.6f, 0.06f, 0.2f), new Vector3(0.3f, 0.12f, 0.3f), CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.5f, 0.5f));
            CineKit.Box(s, new Vector3(0.6f, 0.125f, 0.2f), new Vector3(0.1f, 0.01f, 0.14f), CineKit.Glow(sand, 1.1f), shadows: false);
            CineKit.Box(s, new Vector3(0.6f, 0.22f, 0.9f), new Vector3(0.55f, 0.44f, 0.45f), grime);
            var ghost = CineKit.Person(s, new Vector3(0.6f, 0f, 0.9f), 200f, FrameLook(1), "Hunter 0417");
            Seat(ghost, new Vector3(0.6f, 0.47f, 0.95f));
            Holo(ghost, sand, 0.9f);
            CineKit.PointAt(s, new Vector3(0.6f, 1.2f, 0.3f), sand, 0.5f, 0.8f);
            // The photo of the boy, face up on the floor by the reader: a print (sky, a strip of park, a boy in a blue
            // shirt, a white border) built flat so it reads from above.
            var photo = new GameObject("Photo").transform;
            photo.SetParent(s, false);
            photo.localPosition = new Vector3(0.22f, 0.002f, 0.12f);
            photo.localRotation = Quaternion.Euler(0f, -12f, 0f);
            CineKit.Box(photo, Vector3.zero, new Vector3(0.1f, 0.003f, 0.14f), CineKit.Lit(new Color(0.88f, 0.86f, 0.8f), 0f, 0.3f), shadows: false);
            const float y1 = 0.0018f, y2 = 0.0024f, y3 = 0.003f;
            void Print(Vector3 at, Vector3 size, Color c) => CineKit.Box(photo, at, size, CineKit.Lit(c, 0f, 0.35f), shadows: false);
            void Dot(Vector3 at, float d, Color c)
            {
                var b = CineKit.Ball(photo, at, d, CineKit.Lit(c, 0f, 0.35f));
                b.transform.localScale = new Vector3(d, 0.0005f, d);
                var r = b.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Print(new Vector3(0f, y1, 0.023f), new Vector3(0.088f, 0.0005f, 0.082f), new Color(0.5f, 0.68f, 0.88f));    // sky
            Print(new Vector3(0f, y1, -0.034f), new Vector3(0.088f, 0.0005f, 0.032f), new Color(0.32f, 0.47f, 0.26f));  // grass
            Dot(new Vector3(0.028f, y2, 0.05f), 0.012f, new Color(1f, 0.9f, 0.45f));                                        // sun
            var shirt = new Color(0.25f, 0.42f, 0.78f);
            var jeans = new Color(0.16f, 0.18f, 0.28f);
            var skinC = new Color(0.86f, 0.66f, 0.5f);
            Print(new Vector3(-0.005f, y2, -0.032f), new Vector3(0.007f, 0.0005f, 0.022f), jeans);                       // legs
            Print(new Vector3(0.005f, y2, -0.032f), new Vector3(0.007f, 0.0005f, 0.022f), jeans);
            Print(new Vector3(0f, y2, -0.006f), new Vector3(0.02f, 0.0005f, 0.03f), shirt);                              // shirt
            Print(new Vector3(-0.0145f, y2, -0.004f), new Vector3(0.006f, 0.0005f, 0.024f), shirt);                      // arms
            Print(new Vector3(0.0145f, y2, -0.004f), new Vector3(0.006f, 0.0005f, 0.024f), shirt);
            Dot(new Vector3(-0.0145f, y3, -0.018f), 0.006f, skinC);                                                         // hands
            Dot(new Vector3(0.0145f, y3, -0.018f), 0.006f, skinC);
            Dot(new Vector3(0f, y2, 0.019f), 0.017f, skinC);                                                                // head
            Print(new Vector3(0f, y3, 0.025f), new Vector3(0.017f, 0.0005f, 0.006f), new Color(0.22f, 0.14f, 0.08f));   // hair
            Print(new Vector3(-0.0035f, y3, 0.019f), new Vector3(0.0025f, 0.0005f, 0.0025f), new Color(0.1f, 0.08f, 0.06f));   // eyes
            Print(new Vector3(0.0035f, y3, 0.019f), new Vector3(0.0025f, 0.0005f, 0.0025f), new Color(0.1f, 0.08f, 0.06f));
            Print(new Vector3(0f, y3, 0.0125f), new Vector3(0.007f, 0.0005f, 0.0015f), new Color(0.55f, 0.25f, 0.22f));      // smile
            CineKit.SpotAt(s, new Vector3(0.1f, 0.8f, -0.4f), new Vector3(0.22f, 0.01f, 0.12f), new Color(1f, 0.95f, 0.85f), 1.1f, 16f);
            yield return Settle();
            var gh = HeadOf(ghost, P(0.6f, 1.25f, 0.95f));
            LookAt(ghost, P(-0.5f, 1.2f, -1.5f));
            var facing = P(-0.5f, 1.2f, -1.5f) - gh;

            Shot(9f, P(-2.2f, 1.5f, -2.2f), P(0f, 0.8f, 1.2f), P(-1.7f, 1.45f, -1.6f), P(0.1f, 0.8f, 1.2f), 40f, 36f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● HUNTER 0417  //  PERSONAL LOG  //  WEEK 312", new Color(0.95f, 0.88f, 0.65f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // personal log
            var pp = photo.position;
            Shot(6f, pp + new Vector3(-0.04f, 0.46f, -0.3f), pp, pp + new Vector3(-0.03f, 0.37f, -0.24f), pp, 30f, 27f);
            yield return Line(rec, i++);   // a photo in my boot
            Close(6f, gh, facing, 1.3f, 0.3f, 32f);
            yield return Line(rec, i++);   // sanded it off
            Close(6f, gh, facing, 1.1f, -0.2f, 29f);
            yield return Line(rec, i++);   // it only ever goes up
            // Terminated: red over everything, the replay freezes and falls.
            lamp.color = new Color(1f, 0.15f, 0.2f);
            _flash = 0.3f;
            Stamp("■ HSC  //  CONTRACT TERMINATED", new Color(1f, 0.35f, 0.4f, 0.9f));
            Shot(6f, P(-1.6f, 1.6f, -1.4f), gh + Vector3.down * 0.3f, P(-1.2f, 1.5f, -1.0f), gh + Vector3.down * 0.3f, 36f, 32f);
            yield return Line(rec, i++);   // please remain still
            Also(Collapse(ghost, 1.2f));
            Sfx(CineKit.Beep, 0.6f);
            yield return Wait(1.0f);
            // The reader and the photo beside it, all that is left of him.
            var reader = (P(0.6f, 0.13f, 0.2f) + photo.position) * 0.5f;
            Shot(6f, reader + new Vector3(-0.3f, 0.62f, -0.72f), reader, reader + new Vector3(-0.24f, 0.5f, -0.58f), reader, 36f, 33f);
            yield return Line(rec, i++);   // balance transferred
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== the-watch: time they can't repossess

        IEnumerator MemTheWatch(MemoryRecord rec)
        {
            var h = HomeSet("mem-watch", true);
            var s = h.s;
            // At the table for two: you on the far chair, her on the near one. Morning: the window lights the room (the
            // lamp is put away; against the window it blew out behind your head).
            if (h.lampPole != null) h.lampPole.SetActive(false);
            if (h.lampShade != null) h.lampShade.SetActive(false);
            if (h.lamp != null) h.lamp.enabled = false;
            var dad = HumanDad(s, new Vector3(1.7f, 0f, 1.0f), 180f);
            Seat(dad, new Vector3(1.7f, 0.5f, 1.0f));
            var girl = Girl(s, new Vector3(1.66f, 0f, -0.18f), 0f, true);
            Seat(girl, new Vector3(1.66f, 0.5f, -0.18f));
            var watch = Watch(s, new Vector3(1.66f, 0.765f, 0.42f), Quaternion.Euler(0f, 160f, 0f));
            yield return Settle();
            var dh = HeadOf(dad, P(1.7f, 1.25f, 1.0f));
            var gh = HeadOf(girl, P(1.66f, 1.05f, -0.18f));
            var wp = watch.position;
            LookAt(dad, wp);
            LookAt(girl, wp);
            CineKit.SpotAt(s, new Vector3(0.6f, 2.3f, 0.3f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.93f, 0.82f), 1.2f, 50f, true);
            CineKit.SpotAt(s, new Vector3(2.3f, 2.2f, -0.5f), s.InverseTransformPoint(dh), new Color(1f, 0.9f, 0.78f), 1.0f, 22f);   // his face
            CineKit.SpotAt(s, new Vector3(1.1f, 2.1f, 1.4f), s.InverseTransformPoint(gh), new Color(1f, 0.92f, 0.82f), 0.9f, 22f);   // hers
            CineKit.SpotAt(s, new Vector3(1.4f, 1.4f, 0.1f), s.InverseTransformPoint(wp), new Color(1f, 0.92f, 0.75f), 1.6f, 16f);

            Shot(9f, P(-0.3f, 1.4f, 0.2f), P(1.6f, 1.0f, 0.45f), P(0.1f, 1.35f, 0.25f), P(1.6f, 1.0f, 0.45f), 38f, 34f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● HOME VIDEO  //  SUNDAY MORNING", new Color(1f, 0.9f, 0.7f, 0.85f));
            int i = 0;
            Shot(7f, wp + new Vector3(-0.2f, 0.28f, -0.26f), wp, wp + new Vector3(-0.14f, 0.2f, -0.18f), wp, 30f, 26f);
            yield return Line(rec, i++);   // like it has a heart
            LookAt(dad, gh);
            Close(6f, dh, Vector3.back, 0.95f, -0.25f, 30f);
            yield return Line(rec, i++);   // your grandpa's
            yield return Line(rec, i++);   // they can't repossess time
            LookAt(girl, dh);
            Close(5f, gh, Vector3.forward, 0.75f, 0.22f, 32f);
            yield return Line(rec, i++);   // can I have it
            Close(6f, dh, Vector3.back, 0.85f, 0.2f, 28f);
            yield return Line(rec, i++);   // I'll keep it wound
            yield return FadeBlack(1f, 0.9f);

            // The Rich district: the same watch in a jeweller's case, with a receipt.
            s = NewSet("mem-watch-case");
            Stage(new Color(0.02f, 0.018f, 0.015f), new Color(0.03f, 0.025f, 0.02f), 0f,
                  new Color(0.14f, 0.12f, 0.1f), new Color(0.09f, 0.08f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(6f, 0.2f, 6f), CineKit.Lit(new Color(0.05f, 0.04f, 0.035f), 0.2f, 0.8f), shadows: false);
            CineKit.Box(s, new Vector3(0f, 0.5f, 1.2f), new Vector3(1.4f, 1f, 0.7f), CineKit.Lit(new Color(0.12f, 0.08f, 0.05f), 0.3f, 0.7f));
            CineKit.Box(s, new Vector3(0f, 1.01f, 1.2f), new Vector3(1.2f, 0.02f, 0.5f), CineKit.Lit(new Color(0.25f, 0.04f, 0.06f), 0f, 0.1f));   // velvet
            CineKit.Box(s, new Vector3(0f, 1.2f, 1.2f), new Vector3(1.3f, 0.36f, 0.6f), CineKit.Holo(new Color(0.8f, 0.85f, 0.9f), 0.06f), shadows: false);   // the glass
            var w2 = Watch(s, new Vector3(-0.06f, 1.025f, 1.2f), Quaternion.Euler(0f, 180f, 0f));
            var tag = new GameObject("Tag").transform;
            tag.SetParent(s, false);
            tag.localPosition = new Vector3(0.07f, 1.022f, 1.17f);
            tag.localRotation = Quaternion.Euler(90f, -8f, 0f);
            CineKit.Box(tag, Vector3.zero, new Vector3(0.12f, 0.07f, 0.002f), CineKit.Lit(new Color(0.9f, 0.88f, 0.8f)), shadows: false);
            CineKit.Text3D(tag, new Vector3(0f, 0f, -0.002f), Vector3.forward, "LOT 0001-7\nPATIENT EFFECTS\n400 CR", 0.013f, new Color(0.15f, 0.1f, 0.1f), DeviceFonts.Display, 0.11f, TextAnchor.MiddleCenter, 3);
            CineKit.SpotAt(s, new Vector3(0f, 2.2f, 0.6f), new Vector3(0f, 1.02f, 1.2f), new Color(1f, 0.92f, 0.8f), 1.4f, 20f, true);
            // From in front of the glass, looking down through it: the watch and its price in one frame.
            var cp = P(0.0f, 1.03f, 1.19f);
            Shot(8f, cp + new Vector3(-0.03f, 0.4f, -0.37f), cp, cp + new Vector3(-0.02f, 0.38f, -0.33f), cp, 22f, 19f);
            Stamp("● WATCHMAKER  //  CASE 0001-7", new Color(1f, 0.85f, 0.5f, 0.85f));
            yield return FadeBlack(0f, 0.9f);
            yield return Line(rec, i++);   // sold, four hundred credits
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        /// <summary>A gold pocket watch lying face up, its second hand ticking.</summary>
        static Transform Watch(Transform parent, Vector3 pos, Quaternion rot)
        {
            var w = new GameObject("Gold Watch").transform;
            w.SetParent(parent, false);
            w.localPosition = pos;
            w.localRotation = rot;
            var gold = CineKit.Lit(new Color(1f, 0.76f, 0.33f), 0.55f, 0.7f);   // half metal: fully metallic it mirrored the dark room and read black
            CineKit.Pillar(w, Vector3.zero, 0.052f, 0.012f, gold);
            CineKit.Pillar(w, new Vector3(0f, 0.012f, 0f), 0.044f, 0.001f, CineKit.Lit(new Color(0.95f, 0.93f, 0.86f), 0f, 0.6f), false);
            CineKit.Pillar(w, new Vector3(0f, 0f, 0.03f), 0.012f, 0.008f, gold);   // the crown
            var ink = CineKit.Lit(new Color(0.05f, 0.05f, 0.05f));
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                CineKit.Box(w, new Vector3(Mathf.Sin(a) * 0.018f, 0.0135f, Mathf.Cos(a) * 0.018f), new Vector3(0.0012f, 0.0006f, 0.004f), ink, Quaternion.Euler(0f, k * 30f, 0f), false);
            }
            CineKit.Box(w, new Vector3(0.004f, 0.014f, 0.005f), new Vector3(0.0016f, 0.0006f, 0.012f), ink, Quaternion.Euler(0f, 40f, 0f), false);
            var sec = new GameObject("Second Hand").transform;
            sec.SetParent(w, false);
            sec.localPosition = new Vector3(0f, 0.0145f, 0f);
            CineKit.Box(sec, new Vector3(0f, 0f, 0.008f), new Vector3(0.0008f, 0.0006f, 0.016f), CineKit.Lit(new Color(0.6f, 0.1f, 0.08f)), shadows: false);
            var spin = sec.gameObject.AddComponent<Spin>();
            spin.degreesPerSecond = 6f;
            spin.tick = 1f;
            // The chain, a few links trailing off the table.
            for (int k = 0; k < 8; k++)
                CineKit.Box(w, new Vector3(0f, 0.004f, 0.034f + k * 0.012f), new Vector3(0.004f, 0.003f, 0.01f), gold, Quaternion.Euler(0f, k % 2 == 0 ? 0f : 90f, 0f), false);
            return w;
        }

        // ================================================================== trial-40: the week before the incident

        IEnumerator MemTrial40(MemoryRecord rec)
        {
            var s = ChamberSet("mem-trial", out var t1, out var t2);
            var pink = new Color(1f, 0.4f, 0.78f);
            var subject = Girl(s, Vector3.zero, 0f, false, "Subject 0002");
            // Three decommissioned frames round her, and Kalisky at the glass.
            var frames = new BountyRig[3];
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + 60f) * Mathf.Deg2Rad;
                var fp = new Vector3(Mathf.Sin(a) * 2.6f, 0f, Mathf.Cos(a) * 2.6f);
                frames[k] = CineKit.Person(s, fp, YawTo(fp, Vector3.zero), FrameLook(k), "Frame " + (k + 1));
            }
            var doc = CineKit.Person(s, new Vector3(0.6f, 0.9f, 8.3f), 180f, KaliskyLook(), "Dr. Kalisky");
            yield return Settle();
            var her = HeadOf(subject, P(0f, 1.6f, 0f));
            var kh = HeadOf(doc, P(0.6f, 2.6f, 8.3f));
            foreach (var f in frames) LookAt(f, her);
            LookAt(doc, her);
            LookAt(t1, her);
            LookAt(t2, her);
            LookAt(subject, frames[0] != null && frames[0].Head != null ? frames[0].Head.position : P(0f, 1.6f, 2.6f));
            var glow = CineKit.Point(s, new Vector3(0f, 1.4f, 0.8f), pink, 1f, 6f);
            CineKit.SpotAt(s, new Vector3(0.6f, 2.9f, 7.0f), s.InverseTransformPoint(kh), new Color(0.75f, 0.88f, 1f), 0.55f, 26f);
            CineKit.SpotAt(s, new Vector3(1.4f, 3.2f, -2.2f), s.InverseTransformPoint(her), new Color(1f, 0.92f, 0.95f), 1.2f, 30f, true);

            Shot(9f, P(-1.2f, 2.7f, 6.5f), her + Vector3.down * 0.5f, P(-1.0f, 2.4f, 5.4f), her + Vector3.down * 0.5f, 42f, 38f);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            Stamp("● HSC TEST FACILITY 9  //  CHAMBER B  //  TRIAL 40", new Color(1f, 0.7f, 0.85f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // three decommissioned frames
            Close(6f, kh, her - kh, 1.0f, 0.3f, 30f);
            yield return Line(rec, i++);   // perfect compatibility
            var f0 = frames[0] != null && frames[0].Head != null ? frames[0].Head.position : P(2.2f, 1.7f, 1.3f);
            Close(5f, her, f0 - her, 1.0f, -0.3f, 28f);
            yield return Line(rec, i++);   // are they people
            Close(5f, kh, her - kh, 0.85f, -0.2f, 28f);
            yield return Line(rec, i++);   // they're property
            LookAt(subject, kh);
            Close(5f, her, kh - her, 0.9f, 0.25f, 26f);
            yield return Line(rec, i++);   // I want to go home
            // Suppression up: the pink floods the chamber, the frames go down.
            Also(Ramp(glow, 1f, 7f, 1.2f));
            _flash = 0.7f;
            _shake = 0.4f;
            Sfx(CineKit.Boom, 0.6f);
            foreach (var f in frames) Also(Collapse(f, 0.9f));
            Shot(6f, P(-3.6f, 2.0f, -3.2f), P(0f, 0.9f, 0f), P(-3.0f, 2.2f, -2.6f), P(0f, 0.9f, 0f), 44f, 40f);
            yield return Line(rec, i++);   // compliance 100%
            _shake = 0f;
            Close(6f, kh, her - kh, 1.1f, 0.3f, 30f);
            yield return Line(rec, i++);   // something that fights back
            yield return Wait(0.5f);
            yield return FadeBlack(1f, 1f);
        }

        /// <summary>HSC Testing Facility 9, chamber B: white walls, the observation window and its two technicians.</summary>
        Transform ChamberSet(string name, out BountyRig t1, out BountyRig t2)
        {
            var s = NewSet(name);
            Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.09f, 0.1f), 0.015f,
                  new Color(0.42f, 0.45f, 0.48f), new Color(0.3f, 0.32f, 0.35f), new Color(0.1f, 0.1f, 0.11f));
            var white = CineKit.Lit(new Color(0.8f, 0.82f, 0.84f), 0f, 0.6f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(14f, 0.2f, 14f), white, shadows: false);
            CineKit.Box(s, new Vector3(0f, 5.1f, 0f), new Vector3(14f, 0.2f, 14f), white, shadows: false);
            CineKit.Box(s, new Vector3(-7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), white);
            CineKit.Box(s, new Vector3(7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), white);
            CineKit.Box(s, new Vector3(0f, 2.5f, -7f), new Vector3(14f, 5f, 0.2f), white);
            // Floor markings: a ring round the middle.
            GlowRing(s, new Vector3(0f, 0.005f, 0f), 3.2f, 0.04f, CineKit.Glow(new Color(0.35f, 0.6f, 0.7f), 1.2f), 48);
            // The observation window (north) and the room behind it.
            CineKit.Box(s, new Vector3(0f, 0.9f, 7f), new Vector3(14f, 1.8f, 0.2f), white);
            CineKit.Box(s, new Vector3(0f, 4.3f, 7f), new Vector3(14f, 1.6f, 0.2f), white);
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(side * 6f, 2.6f, 7f), new Vector3(2f, 1.6f, 0.2f), white);
            CineKit.Box(s, new Vector3(0f, 2.6f, 7f), new Vector3(10f, 1.6f, 0.04f), CineKit.Holo(new Color(0.35f, 0.55f, 0.65f), 0.12f), shadows: false);
            CineKit.Box(s, new Vector3(0f, 0.85f, 9f), new Vector3(10f, 0.1f, 4f), CineKit.Lit(new Color(0.25f, 0.27f, 0.3f)), shadows: false);
            CineKit.Box(s, new Vector3(0f, 2.6f, 10.8f), new Vector3(10f, 3.6f, 0.2f), CineKit.Lit(new Color(0.18f, 0.2f, 0.22f)));
            CineKit.Text3D(s, new Vector3(0f, 4.4f, 6.88f), Vector3.forward, "HSC TESTING FACILITY 9  //  CHAMBER B", 0.22f, new Color(0.2f, 0.4f, 0.5f), DeviceFonts.Display, 8f);
            t1 = CineKit.Person(s, new Vector3(-2f, 0.9f, 8.4f), 180f, HumanFactory.Staff(Outfit.Doctor, 41), "Technician");
            t2 = CineKit.Person(s, new Vector3(1.8f, 0.9f, 8.6f), 190f, HumanFactory.Staff(Outfit.Doctor, 43), "Technician 2");
            CineKit.Spot(s, new Vector3(0f, 4.9f, 0f), Vector3.down, new Color(0.9f, 0.95f, 1f), 8f, 7f, 50f, true);
            CineKit.PointAt(s, new Vector3(0f, 2.8f, 8.2f), new Color(0.6f, 0.8f, 1f), 0.6f, 1.5f);
            CineKit.PointAt(s, new Vector3(-0.6f, 3.3f, 7.6f), new Color(0.75f, 0.88f, 1f), 0.6f, 1.8f);
            return s;
        }

        // ================================================================== orchestrated: Kalisky's private notes

        IEnumerator MemOrchestrated(MemoryRecord rec)
        {
            var s = NewSet("mem-office");
            Stage(new Color(0.01f, 0.012f, 0.02f), new Color(0.02f, 0.025f, 0.04f), 0.006f,
                  new Color(0.12f, 0.13f, 0.17f), new Color(0.07f, 0.075f, 0.1f), new Color(0.02f, 0.02f, 0.025f), 600f);
            var cyan = new Color(0.3f, 0.85f, 1f);
            var green = new Color(0.5f, 1f, 0.7f);
            var floor = CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.3f, 0.85f);
            var wall = CineKit.Lit(new Color(0.16f, 0.15f, 0.15f), 0f, 0.3f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f), floor, shadows: false);
            CineKit.Box(s, new Vector3(0f, 3.25f, 0f), new Vector3(10f, 0.1f, 10f), wall, shadows: false);
            CineKit.Box(s, new Vector3(-5f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 10f), wall);
            CineKit.Box(s, new Vector3(5f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 10f), wall);
            CineKit.Box(s, new Vector3(0f, 1.6f, -5f), new Vector3(10f, 3.2f, 0.2f), wall);
            // The north wall is glass: the Rich district at night, far below.
            for (int k = -2; k <= 2; k++)
                CineKit.Box(s, new Vector3(k * 2.2f, 1.6f, 4.9f), new Vector3(0.08f, 3.2f, 0.08f), wall);
            var rng = new System.Random(37);
            var win = CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.4f);
            var winCold = CineKit.Glow(new Color(0.55f, 0.75f, 1f), 1.4f);
            for (int k = 0; k < 40; k++)
            {
                float x = -70f + k * 3.6f + (float)rng.NextDouble() * 2f, z = 40f + (float)rng.NextDouble() * 60f;
                float hgt = 20f + (float)rng.NextDouble() * 60f;
                CineKit.Box(s, new Vector3(x, hgt * 0.5f - 60f, z), new Vector3(3f, hgt, 3f), CineKit.Lit(new Color(0.03f, 0.035f, 0.05f)), shadows: false);
                for (int w = 0; w < 5; w++)
                    if (rng.NextDouble() < 0.55)
                        CineKit.Box(s, new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 2.2f, -60f + (float)rng.NextDouble() * hgt, z - 1.51f), new Vector3(0.6f, 0.4f, 0.02f), rng.NextDouble() < 0.5 ? win : winCold, shadows: false);
            }
            // Kalisky's desk and the holo table beside it.
            var desk = CineKit.Lit(new Color(0.08f, 0.06f, 0.05f), 0.2f, 0.75f);
            CineKit.Box(s, new Vector3(-1.2f, 0.74f, 1.2f), new Vector3(1.8f, 0.06f, 0.8f), desk);
            CineKit.Box(s, new Vector3(-1.2f, 0.37f, 1.55f), new Vector3(1.7f, 0.72f, 0.06f), desk);
            CineKit.Pillar(s, new Vector3(-0.6f, 0.77f, 1.3f), 0.12f, 0.02f, CineKit.Lit(new Color(0.6f, 0.55f, 0.4f), 0.9f, 0.6f));
            CineKit.Pillar(s, new Vector3(-0.6f, 0.79f, 1.3f), 0.02f, 0.35f, CineKit.Lit(new Color(0.6f, 0.55f, 0.4f), 0.9f, 0.6f));
            CineKit.Ball(s, new Vector3(-0.6f, 1.16f, 1.3f), 0.12f, CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.6f));
            CineKit.PointAt(s, new Vector3(-0.6f, 1.2f, 1.1f), new Color(1f, 0.82f, 0.6f), 0.7f, 1f, true);
            CineKit.Pillar(s, new Vector3(1.2f, 0f, 0.6f), 1.4f, 0.8f, CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.6f));
            CineKit.Pillar(s, new Vector3(1.2f, 0.8f, 0.6f), 1.3f, 0.01f, CineKit.Glow(cyan * 0.4f, 1f), false);
            // The map: the Slums' streets, the road home, the truck's route, and the two of them in the car.
            var map = new GameObject("Map").transform;
            map.SetParent(s, false);
            map.localPosition = new Vector3(1.2f, 0.84f, 0.6f);
            var gridM = CineKit.Glow(cyan, 1.2f);
            for (int k = -2; k <= 2; k++)
            {
                CineKit.Box(map, new Vector3(k * 0.13f, 0f, 0f), new Vector3(0.006f, 0.002f, 1.0f), gridM, shadows: false);
                CineKit.Box(map, new Vector3(0f, 0f, k * 0.13f), new Vector3(1.0f, 0.002f, 0.006f), gridM, shadows: false);
            }
            var routeM = CineKit.Glow(new Color(1f, 0.2f, 0.25f), 4f);
            CineKit.Box(map, new Vector3(-0.13f, 0.003f, -0.05f), new Vector3(0.012f, 0.003f, 0.62f), routeM, shadows: false);
            CineKit.Box(map, new Vector3(0.05f, 0.003f, 0.26f), new Vector3(0.36f, 0.003f, 0.012f), routeM, shadows: false);
            var home = CineKit.Glow(new Color(0.4f, 0.65f, 1f), 4f);
            var car = CineKit.Box(map, new Vector3(-0.13f, 0.012f, 0.18f), new Vector3(0.025f, 0.015f, 0.045f), home, shadows: false).transform;
            var truck = CineKit.Box(map, new Vector3(0.23f, 0.014f, 0.26f), new Vector3(0.06f, 0.02f, 0.03f), routeM, shadows: false).transform;
            CineKit.Text3D(map, new Vector3(0.28f, 0.1f, 0.34f), Vector3.forward, "FREIGHT UNIT 9\nDRIVER PROFILE: WIPED", 0.022f, new Color(1f, 0.5f, 0.5f), DeviceFonts.Display, 0.4f, TextAnchor.MiddleLeft, 2);
            // The family, as a file photo hanging over the map.
            var photo = new GameObject("File Photo").transform;
            photo.SetParent(map, false);
            photo.localPosition = new Vector3(-0.32f, 0.12f, 0.36f);
            photo.localScale = Vector3.one * 0.16f;
            Holo(HumanDad(photo, new Vector3(-0.38f, 0f, 0f), 180f, "File: Father"), cyan, 1.2f);
            // (The built figure, not the scan: the scan model sizes itself in world space and ignores the photo's scale.)
            Holo(CineKit.Person(photo, new Vector3(0.38f, 0f, 0f), 180f, DaughterLook(), "File: Daughter", 0.66f), new Color(1f, 0.55f, 0.8f), 1.2f);
            CineKit.Text3D(map, new Vector3(-0.32f, 0.47f, 0.36f), Vector3.forward, "CANDIDATES  //  FLAT 4B\nNO MEDICAL CARDS ON FILE", 0.022f, cyan, DeviceFonts.Display, 0.5f, TextAnchor.MiddleCenter, 2);
            CineKit.PointAt(s, new Vector3(1.2f, 1.3f, 0.6f), cyan, 0.5f, 0.6f);
            // Kalisky at the window; the technician on a holo call by the desk.
            var kPos = new Vector3(-0.4f, 0f, 3.4f);
            var tPos = new Vector3(-2.6f, 0f, 0.4f);
            var doc = CineKit.Person(s, kPos, YawTo(kPos, tPos), KaliskyLook(), "Dr. Kalisky");
            CineKit.Pillar(s, tPos, 0.5f, 0.06f, CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.6f));
            var tech = CineKit.Person(s, tPos + new Vector3(0f, 0.06f, 0f), YawTo(tPos, kPos), TechLook(23), "Technician (call)");
            Holo(tech, cyan, 0.8f);
            yield return Settle();
            var kh = HeadOf(doc, P(kPos.x, 1.72f, kPos.z));
            var th = HeadOf(tech, P(tPos.x, 1.75f, tPos.z));
            LookAt(doc, map.position);
            LookAt(tech, kh);
            CineKit.SpotAt(s, s.InverseTransformPoint(kh) + new Vector3(0.9f, 0.8f, -1.6f), s.InverseTransformPoint(kh), new Color(0.75f, 0.8f, 0.95f), 1.3f, 26f, true);
            var mp = map.position;

            Shot(10f, P(2.6f, 1.7f, -2.6f), kh + Vector3.down * 0.3f, P(2.0f, 1.65f, -1.8f), kh + Vector3.down * 0.3f, 42f, 38f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.9f);
            Stamp("● DR. KALISKY  //  PRIVATE DICTATION", new Color(0.6f, 1f, 0.75f, 0.85f));
            int i = 0;
            yield return Line(rec, i++);   // a parent and a child
            Close(6f, th, kh - th, 1.2f, 0.3f, 30f);
            yield return Line(rec, i++);   // candidates in the Slums
            // High over the table so the file photo above the map stays in frame with the route.
            var mapAt = mp + new Vector3(-0.1f, 0.16f, 0.18f);
            Shot(8f, mp + new Vector3(-0.25f, 0.95f, -0.9f), mapAt, mp + new Vector3(-0.2f, 0.82f, -0.72f), mapAt, 40f, 37f);
            Also(Slide(truck, truck.localPosition, new Vector3(-0.11f, 0.014f, 0.26f), 6f));
            yield return Line(rec, i++);   // route a freight truck
            Close(5f, th, kh - th, 0.95f, -0.25f, 28f);
            yield return Line(rec, i++);   // if neither survives
            LookAt(doc, th);
            Close(6f, kh, th - kh, 1.1f, 0.3f, 28f);
            yield return Line(rec, i++);   // another family
            Close(6f, kh, th - kh, 0.9f, -0.2f, 26f);
            yield return Line(rec, i++);   // file it under accident
            var file = new GameObject("Stamp").transform;
            file.SetParent(map, false);
            file.localPosition = new Vector3(-0.32f, 0.3f, 0.3f);
            CineKit.Text3D(file, Vector3.zero, Vector3.forward, "ACCIDENT", 0.08f, new Color(1f, 0.25f, 0.3f), DeviceFonts.Heavy, 0.6f);
            _flash = 0.25f;
            Sfx(CineKit.Boom, 0.5f);
            Shot(6f, mp + new Vector3(-0.3f, 0.45f, -0.6f), mp + new Vector3(-0.32f, 0.3f, 0.3f), mp + new Vector3(-0.3f, 0.4f, -0.45f), mp + new Vector3(-0.32f, 0.3f, 0.3f), 32f, 29f);
            yield return Line(rec, i++);   // reclassified: accident
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        IEnumerator Slide(Transform t, Vector3 from, Vector3 to, float seconds)
        {
            for (float k = 0f; k < seconds; k += Time.unscaledDeltaTime)
            {
                if (t == null) yield break;
                t.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k / seconds));
                yield return null;
            }
            if (t != null) t.localPosition = to;
        }
    }
}
