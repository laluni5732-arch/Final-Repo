using System.Collections.Generic;
using Devices;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// The things you use in missions (<see cref="PropKind"/>): a terminal, a safe, a case, a freezer, a valve, a charge
    /// to plant... Each is built at a pose whose front (+Z) faces where you stand, with an E trigger in front of it and
    /// a light that changes once it's been used (<see cref="MarkUsed"/>).
    /// </summary>
    public static class StoryProps
    {
        static readonly Color Ready = new Color(1f, 0.75f, 0.25f);
        static readonly Color Done = new Color(0.35f, 1f, 0.5f);

        /// <summary>Builds a prop of <paramref name="kind"/> at the world <paramref name="pose"/> under <paramref name="parent"/>.</summary>
        public static StoryProp Build(PropKind kind, Transform parent, Pose pose, out GameObject root)
        {
            var t = new GameObject("Prop - " + kind).transform;
            t.SetParent(parent, true);
            t.SetPositionAndRotation(pose.position, pose.rotation);
            root = t.gameObject;
            float useHeight = 1f;
            switch (kind)
            {
                case PropKind.Terminal:
                    Body(t, new Vector3(0f, 0.55f, -0.1f), new Vector3(1.1f, 1.1f, 0.6f), new Color(0.15f, 0.17f, 0.19f), 0.5f);
                    CineKit.Box(t, new Vector3(0f, 1.45f, -0.15f), new Vector3(1f, 0.65f, 0.05f), CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.5f, 0.6f));
                    Screen(t, new Vector3(0f, 1.45f, -0.12f), new Vector2(0.9f, 0.55f), new Color(0.08f, 0.28f, 0.3f));
                    CineKit.Text3D(t, new Vector3(0f, 1.5f, -0.11f), Vector3.back, "ACCESS PORT\n<color=#7dffe0>STANDING BY</color>", 0.06f, new Color(0.7f, 1f, 0.95f), DeviceFonts.Display, 0.85f, TextAnchor.MiddleCenter, 2);
                    break;
                case PropKind.Safe:
                    Body(t, new Vector3(0f, 0.6f, -0.1f), new Vector3(1f, 1.2f, 0.9f), new Color(0.25f, 0.26f, 0.28f), 0.9f);
                    CineKit.Pillar(t, new Vector3(0.2f, 0.6f, 0.36f), 0.18f, 0.04f, CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f));
                    CineKit.Box(t, new Vector3(0.2f, 0.65f, 0.36f), new Vector3(0.18f, 0.18f, 0.04f), CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f), Quaternion.Euler(90f, 0f, 0f));
                    useHeight = 0.7f;
                    break;
                case PropKind.Case:
                case PropKind.Files:
                case PropKind.Tape:
                {
                    // On a pedestal / table: a briefcase, a stack of folders or a tape reel in a case.
                    Body(t, new Vector3(0f, 0.45f, -0.05f), new Vector3(1f, 0.9f, 0.7f), new Color(0.2f, 0.13f, 0.08f), 0.1f, 0.7f);
                    if (kind == PropKind.Case)
                    {
                        CineKit.Box(t, new Vector3(0f, 0.97f, -0.05f), new Vector3(0.6f, 0.14f, 0.42f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 1f, 0.75f));
                        CineKit.Box(t, new Vector3(0f, 0.97f, 0.165f), new Vector3(0.14f, 0.04f, 0.02f), CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.8f, 0.6f));
                    }
                    else if (kind == PropKind.Files)
                        for (int i = 0; i < 4; i++)
                            CineKit.Box(t, new Vector3(-0.15f + i * 0.1f, 0.93f + i * 0.03f, -0.05f), new Vector3(0.32f, 0.05f, 0.42f), CineKit.Lit(i % 2 == 0 ? new Color(0.85f, 0.75f, 0.45f) : new Color(0.6f, 0.2f, 0.15f)), Quaternion.Euler(0f, i * 9f, 0f));
                    else
                    {
                        CineKit.Box(t, new Vector3(0f, 0.95f, -0.05f), new Vector3(0.4f, 0.1f, 0.3f), CineKit.Lit(new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.8f));
                        CineKit.Pillar(t, new Vector3(-0.08f, 1f, -0.05f), 0.14f, 0.02f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.2f, 0.4f), false);
                        CineKit.Pillar(t, new Vector3(0.08f, 1f, -0.05f), 0.14f, 0.02f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.2f, 0.4f), false);
                        CineKit.Text3D(t, new Vector3(0f, 1.03f, -0.05f), Vector3.down, "RALLY // NOV 3026", 0.025f, new Color(1f, 0.8f, 0.4f), DeviceFonts.Display, 0.4f);
                    }
                    break;
                }
                case PropKind.Crate:
                    Body(t, new Vector3(0f, 0.5f, -0.1f), new Vector3(1.2f, 1f, 1f), new Color(0.35f, 0.27f, 0.16f), 0f, 0.3f);
                    CineKit.Text3D(t, new Vector3(0f, 0.6f, 0.41f), Vector3.back, "HSC", 0.25f, new Color(0.15f, 0.12f, 0.08f), DeviceFonts.Heavy, 1f);
                    break;
                case PropKind.Display:
                {
                    Body(t, new Vector3(0f, 0.45f, -0.1f), new Vector3(1.4f, 0.9f, 0.7f), new Color(0.12f, 0.08f, 0.06f), 0.3f, 0.6f);
                    CineKit.Box(t, new Vector3(0f, 1.15f, -0.1f), new Vector3(1.36f, 0.5f, 0.66f), CineKit.Lit(new Color(0.7f, 0.85f, 0.9f), 0.2f, 0.95f), shadows: false);
                    CineKit.TeddyBear(t, new Vector3(-0.3f, 0.92f, -0.1f), Quaternion.Euler(0f, 180f, 0f), 0.3f);
                    CineKit.Pillar(t, new Vector3(0.3f, 0.92f, -0.1f), 0.12f, 0.03f, CineKit.Lit(new Color(1f, 0.82f, 0.35f), 1f, 0.85f), false);
                    useHeight = 1f;
                    break;
                }
                case PropKind.Charge:
                    // A support pillar to stick the charge on.
                    Body(t, new Vector3(0f, 1.6f, -0.35f), new Vector3(0.6f, 3.2f, 0.6f), new Color(0.4f, 0.4f, 0.38f), 0f, 0.25f);
                    Used(t, () =>
                    {
                        var g = new GameObject("Charge");
                        g.transform.SetParent(t, false);
                        CineKit.Box(g.transform, new Vector3(0f, 1.1f, -0.03f), new Vector3(0.35f, 0.25f, 0.12f), CineKit.Lit(new Color(0.3f, 0.3f, 0.2f), 0.2f, 0.4f));
                        var blink = CineKit.Point(g.transform, new Vector3(0f, 1.25f, 0.1f), new Color(1f, 0.1f, 0.05f), 1.5f, 1.5f);
                        blink.gameObject.AddComponent<Blink>().light = blink;
                        return g;
                    });
                    useHeight = 1.1f;
                    break;
                case PropKind.Valve:
                    Body(t, new Vector3(0f, 1f, -0.3f), new Vector3(0.5f, 2f, 0.5f), new Color(0.3f, 0.35f, 0.38f), 0.8f, 0.45f);
                    CineKit.Box(t, new Vector3(0f, 1.1f, 0f), new Vector3(0.12f, 0.12f, 0.4f), CineKit.Lit(new Color(0.4f, 0.42f, 0.45f), 0.9f, 0.5f));
                    var wheel = CineKit.Pillar(t, new Vector3(0f, 1.1f, 0.2f), 0.55f, 0.06f, CineKit.Lit(new Color(0.75f, 0.12f, 0.08f), 0.5f, 0.5f));
                    wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case PropKind.Freezer:
                    Body(t, new Vector3(0f, 0.95f, -0.15f), new Vector3(1f, 1.9f, 0.8f), new Color(0.82f, 0.85f, 0.88f), 0.3f, 0.6f);
                    CineKit.Box(t, new Vector3(0f, 1.2f, 0.26f), new Vector3(0.7f, 1f, 0.02f), CineKit.Lit(new Color(0.5f, 0.75f, 0.85f), 0.2f, 0.95f), shadows: false);
                    for (int i = 0; i < 6; i++)
                        CineKit.Box(t, new Vector3(-0.2f + (i % 3) * 0.2f, 0.95f + (i / 3) * 0.4f, 0.1f), new Vector3(0.12f, 0.2f, 0.12f), CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.6f), shadows: false);
                    useHeight = 1.1f;
                    break;
                case PropKind.Transmitter:
                    Body(t, new Vector3(0f, 0.6f, -0.2f), new Vector3(0.9f, 1.2f, 0.7f), new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.5f);
                    CineKit.Box(t, new Vector3(0f, 2f, -0.2f), new Vector3(0.06f, 1.8f, 0.06f), CineKit.Lit(new Color(0.6f, 0.6f, 0.62f), 1f, 0.6f));
                    CineKit.Ball(t, new Vector3(0f, 2.95f, -0.2f), 0.14f, CineKit.Glow(new Color(0.8f, 0.5f, 1f), 3f));
                    break;
                case PropKind.Pylon:
                    Body(t, new Vector3(0f, 1.4f, -0.3f), new Vector3(0.7f, 2.8f, 0.7f), new Color(0.85f, 0.88f, 0.92f), 0.4f, 0.6f);
                    CineKit.Box(t, new Vector3(0f, 2.9f, -0.3f), new Vector3(0.9f, 0.15f, 0.9f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), shadows: false);
                    CineKit.Text3D(t, new Vector3(0f, 2f, 0.06f), Vector3.back, "HSC", 0.2f, new Color(0.2f, 0.5f, 0.8f), DeviceFonts.Heavy, 0.7f);
                    break;
                case PropKind.Car:
                {
                    // A car side-on: you work at its driver's door.
                    var car = new GameObject("Car").transform;
                    car.SetParent(t, false);
                    car.localPosition = new Vector3(0f, 0f, -1.3f);
                    car.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    try { Vehicles.CarDisplay.Build(car, CyberpunkCity.CityCarFactory.Kind.Suv, CineKit.Lit(new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.85f), true); }
                    catch (System.Exception e) { Debug.LogException(e); Body(car, new Vector3(0f, 0.75f, 0f), new Vector3(1.9f, 1.5f, 4.5f), new Color(0.1f, 0.1f, 0.1f), 0.6f); }
                    useHeight = 1f;
                    break;
                }
                case PropKind.Locker:
                    // A loose floorboard in a worn floor.
                    CineKit.Box(t, new Vector3(0f, 0.01f, -0.2f), new Vector3(1.4f, 0.02f, 0.9f), CineKit.Lit(new Color(0.25f, 0.18f, 0.12f), 0f, 0.3f), shadows: false);
                    CineKit.Box(t, new Vector3(0.1f, 0.03f, -0.2f), new Vector3(0.22f, 0.03f, 0.85f), CineKit.Lit(new Color(0.32f, 0.22f, 0.14f), 0f, 0.3f), Quaternion.Euler(0f, 0f, 4f), false);
                    useHeight = 0.4f;
                    break;
                case PropKind.Body:
                {
                    // A slumped cyborg body against the wall.
                    var metal = CineKit.Lit(new Color(0.5f, 0.52f, 0.56f), 0.8f, 0.4f);
                    var dark = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.4f);
                    CineKit.Box(t, new Vector3(0f, 0.35f, -0.35f), new Vector3(0.5f, 0.7f, 0.3f), dark, Quaternion.Euler(-15f, 0f, 0f));
                    CineKit.Ball(t, new Vector3(0.05f, 0.85f, -0.4f), 0.25f, metal, true);
                    CineKit.Box(t, new Vector3(-0.12f, 0.1f, 0.05f), new Vector3(0.16f, 0.16f, 0.8f), dark);
                    CineKit.Box(t, new Vector3(0.12f, 0.1f, 0.05f), new Vector3(0.16f, 0.16f, 0.8f), dark, Quaternion.Euler(0f, 12f, 0f));
                    CineKit.Box(t, new Vector3(-0.32f, 0.3f, -0.25f), new Vector3(0.12f, 0.5f, 0.12f), metal, Quaternion.Euler(0f, 0f, 20f));
                    CineKit.Ball(t, new Vector3(0.08f, 0.9f, -0.27f), 0.06f, CineKit.Glow(new Color(0.3f, 0.9f, 1f), 2f));
                    Block(t, new Vector3(0f, 0.4f, -0.25f), new Vector3(0.7f, 0.8f, 0.8f));
                    useHeight = 0.5f;
                    break;
                }
            }
            // The status light: amber until used, then green.
            var lamp = CineKit.Box(t, new Vector3(0.38f, useHeight + 0.55f, 0.05f), new Vector3(0.08f, 0.08f, 0.08f), CineKit.Glow(Ready, 4f), shadows: false);
            lamp.name = "Status";
            var l = CineKit.PointAt(t, new Vector3(0f, useHeight + 0.8f, 0.7f), Ready, 0.8f, 1.2f);
            l.name = "Status Light";
            // The E trigger in front of it.
            var go = new GameObject("Use");
            go.transform.SetParent(t, false);
            go.transform.localPosition = new Vector3(0f, Mathf.Max(0.6f, useHeight), 0.35f);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.4f, 1.8f, 1.2f);
            col.isTrigger = true;
            var p = go.AddComponent<StoryProp>();
            return p;
        }

        /// <summary>The prop has been used: its light goes green (and a planted charge appears).</summary>
        public static void MarkUsed(StoryProp p)
        {
            if (p == null) return;
            var t = p.transform.parent != null ? p.transform.parent : p.transform;
            var status = t.Find("Status");
            if (status != null) status.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Glow(Done, 4f);
            var light = t.Find("Status Light");
            if (light != null) light.GetComponent<Light>().color = Done;
            var on = t.GetComponent<OnUse>();
            if (on != null && on.make != null && on.made == null) on.made = on.make();
            var screen = t.Find("Screen");
            if (screen != null) screen.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Glow(new Color(0.1f, 0.35f, 0.15f), 1.6f);
        }

        // ------------------------------------------------------------------ bits

        static GameObject Body(Transform t, Vector3 c, Vector3 size, Color col, float metallic, float smooth = 0.5f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Body";
            go.transform.SetParent(t, false);
            go.transform.localPosition = c;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Lit(col, metallic, smooth);
            return go;
        }

        static void Screen(Transform t, Vector3 c, Vector2 size, Color col)
        {
            var go = CineKit.Box(t, c, new Vector3(size.x, size.y, 0.01f), CineKit.Glow(col, 1.4f), shadows: false);
            go.name = "Screen";
        }

        static void Block(Transform t, Vector3 c, Vector3 size)
        {
            var go = new GameObject("Bound");
            go.transform.SetParent(t, false);
            go.transform.localPosition = c;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Used(Transform t, System.Func<GameObject> make) => t.gameObject.AddComponent<OnUse>().make = make;

        sealed class OnUse : MonoBehaviour
        {
            public System.Func<GameObject> make;
            public GameObject made;
        }

        /// <summary>A light that blinks (a planted charge).</summary>
        sealed class Blink : MonoBehaviour
        {
            public Light light;
            float _base = -1f;

            void Update()
            {
                if (light == null) return;
                if (_base < 0f) _base = light.intensity;
                light.intensity = Mathf.Repeat(Time.time, 0.8f) < 0.15f ? _base : 0f;
            }
        }
    }

    /// <summary>The den's and the club's traps: shock plates that cycle on and off, and laser tripwires.</summary>
    public sealed class StoryHazard : MonoBehaviour
    {
        enum Kind { Plate, Laser }

        Kind _kind;
        Vector2 _size;
        float _length, _phase, _nextHit;
        Renderer _glow;
        Light _light;
        Material _on, _off;
        static readonly Color Shock = new Color(0.35f, 0.75f, 1f);
        static readonly Color LaserRed = new Color(1f, 0.12f, 0.1f);

        const float Period = 5f;

        /// <summary>A plate on the floor at <paramref name="local"/>: live for half of every five seconds.</summary>
        public static StoryHazard ShockPlate(Transform root, Vector3 local, Vector2 size, float phase)
        {
            var go = new GameObject("Shock Plate");
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            var h = go.AddComponent<StoryHazard>();
            h._kind = Kind.Plate;
            h._size = size;
            h._phase = phase;
            CineKit.Box(go.transform, Vector3.zero, new Vector3(size.x, 0.02f, size.y), CineKit.Lit(new Color(0.2f, 0.22f, 0.25f), 0.9f, 0.6f), shadows: false);
            h._on = CineKit.Glow(Shock, 3f);
            h._off = CineKit.Glow(Shock * 0.15f, 1f);
            h._glow = CineKit.Box(go.transform, new Vector3(0f, 0.015f, 0f), new Vector3(size.x - 0.2f, 0.01f, size.y - 0.2f), h._off, shadows: false).GetComponent<Renderer>();
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(0f, k * 90f, 0f);
                CineKit.Box(go.transform, rot * new Vector3(0f, 0.02f, size.y * 0.5f - 0.05f), rot * new Vector3(size.x, 0.02f, 0.06f), CineKit.Glow(new Color(1f, 0.85f, 0.2f), 1.5f), shadows: false);
            }
            h._light = CineKit.Point(go.transform, new Vector3(0f, 0.4f, 0f), Shock, 0f, 3f);
            return h;
        }

        /// <summary>A laser across a lane, <paramref name="length"/> long along local X at <paramref name="local"/> (height included); <paramref name="phase"/> &lt; 0: always on.</summary>
        public static StoryHazard Laser(Transform root, Vector3 local, float length, float yaw, float phase)
        {
            var go = new GameObject("Laser Tripwire");
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var h = go.AddComponent<StoryHazard>();
            h._kind = Kind.Laser;
            h._length = length;
            h._phase = phase;
            h._on = CineKit.Glow(LaserRed, 6f);
            h._off = CineKit.Glow(LaserRed * 0.1f, 1f);
            h._glow = CineKit.Box(go.transform, Vector3.zero, new Vector3(length, 0.025f, 0.025f), h._on, shadows: false).GetComponent<Renderer>();
            var emitter = CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.5f);
            CineKit.Box(go.transform, new Vector3(-length * 0.5f, -local.y * 0.5f, 0f), new Vector3(0.12f, local.y + 0.2f, 0.12f), emitter);
            CineKit.Box(go.transform, new Vector3(length * 0.5f, -local.y * 0.5f, 0f), new Vector3(0.12f, local.y + 0.2f, 0.12f), emitter);
            h._light = CineKit.Point(go.transform, Vector3.zero, LaserRed, 0.6f, 2.5f);
            return h;
        }

        bool Live
        {
            get
            {
                if (_phase < 0f) return true;
                float t = Mathf.Repeat(Time.time + _phase, Period);
                return _kind == Kind.Plate ? t < Period * 0.5f : t < Period * 0.7f;
            }
        }

        void Update()
        {
            bool live = Live;
            if (_glow != null) _glow.sharedMaterial = live ? _on : _off;
            if (_light != null) _light.intensity = live ? (_kind == Kind.Plate ? 2.5f + Mathf.PerlinNoise(Time.time * 20f, 0f) * 2f : 0.6f) : 0f;
            if (!live || Time.time < _nextHit) return;
            var hp = Districts.LocalPlayer.Health;
            if (hp == null || !hp.IsAlive) return;
            var p = transform.InverseTransformPoint(Districts.LocalPlayer.Position);
            bool hit = _kind == Kind.Plate
                ? Mathf.Abs(p.x) < _size.x * 0.5f && Mathf.Abs(p.z) < _size.y * 0.5f && p.y < 0.6f && p.y > -0.5f
                : Mathf.Abs(p.x) < _length * 0.5f && Mathf.Abs(p.z) < 0.45f && p.y < 0.2f && p.y > -transform.localPosition.y - 0.3f;
            if (!hit) return;
            float dmg = _kind == Kind.Plate ? 9f : 16f;
            hp.TakeDamage(dmg, Districts.LocalPlayer.Position, Vector3.up);
            _nextHit = Time.time + (_kind == Kind.Plate ? 0.5f : 1f);
            if (_kind == Kind.Laser) Bounties.BountyFX.Sound(Bounties.BountyFX.Thud, transform.position, 0.5f, 3f);
        }
    }
}
