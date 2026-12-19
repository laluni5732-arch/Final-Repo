using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using UnityEngine;
using UnityEngine.UI;
using Voices;

namespace Story
{
    public partial class IntroCinematic
    {
        IEnumerable<(string name, Func<IEnumerator> body)> IntroScenes()
        {
            yield return ("rally", Rally);
            yield return ("hsc", Hsc);
            yield return ("wars", Wars);
            yield return ("city", City);
            yield return ("crash", Crash);
            yield return ("surgery", Surgery);
            yield return ("debt", Debt);
            yield return ("tower", Tower);
        }

        // ================================================================== 1. November 3026: Stalbert's rally

        IEnumerator Rally()
        {
            var s = NewSet("rally");
            Stage(new Color(0.012f, 0.016f, 0.035f), new Color(0.02f, 0.03f, 0.06f), 0.022f,
                  new Color(0.16f, 0.18f, 0.28f), new Color(0.09f, 0.09f, 0.14f), new Color(0.03f, 0.03f, 0.04f));
            RallySet(s, out var stalbertHead);

            Shot(17f, P(0f, 2.0f, -15f), P(0f, 2.7f, 10f), P(0f, 2.5f, -3.5f), P(0f, 2.7f, 10f), 38f, 33f);
            Also(FadeBlack(0f, 2.2f));
            Also(TitleCard("NOVEMBER 3026", "THE UNITED STATES ELECTIONS", 0.8f, 4.2f));
            yield return Wait(5.4f);
            yield return Narrate("November, 3026. America is choosing a president.", "November, thirty twenty-six. America is choosing a president.");
            yield return Narrate("One candidate speaks for the people no one else will. Synths. Cyborgs.");
            Shot(14f, P(1.7f, 2.75f, 6.3f), stalbertHead, P(0.85f, 2.8f, 7.6f), stalbertHead, 30f, 24f);
            yield return Wait(0.5f);
            yield return Say(VoiceCast.Stalbert, "Malik \"AI\" Stalbert", CStalbert,
                "Regardless of whether we were born, built, augmented, or assembled, we deserve the right to determine who we are and how we exist.");
            yield return Wait(0.4f);
            Shot(13f, P(-10f, 6.5f, -0.5f), P(0f, 2f, 7f), P(-6.5f, 4.5f, 2.5f), P(0f, 2.3f, 8f), 40f, 36f);
            yield return Narrate("Malik \"AI\" Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.",
                "Malik, A.I., Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.");
            yield return FadeBlack(1f, 0.9f);
        }

        /// <summary>The rally hall (the intro and the rally tape): stage, backdrop, Stalbert at the podium, the crowd, the lights.</summary>
        void RallySet(Transform s, out Vector3 stalbertHead)
        {
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0.2f, 90f), CineKit.Lit(new Color(0.045f, 0.05f, 0.06f), 0.1f, 0.78f), shadows: false);
            // The stage, its backdrop and the podium.
            CineKit.Box(s, new Vector3(0f, 0.6f, 10.5f), new Vector3(14f, 1.2f, 6f), CineKit.Lit(new Color(0.07f, 0.08f, 0.1f), 0.3f, 0.6f));
            CineKit.Box(s, new Vector3(0f, 1.21f, 7.51f), new Vector3(14.02f, 0.05f, 0.05f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 2f), shadows: false);
            CineKit.Box(s, new Vector3(0f, 5f, 13.6f), new Vector3(22f, 10f, 0.4f), CineKit.Lit(new Color(0.03f, 0.05f, 0.1f), 0f, 0.3f));
            const float wall = 13.37f;
            CineKit.Text3D(s, new Vector3(0f, 6.5f, wall), Vector3.forward, "STALBERT", 1.8f, Color.white, DeviceFonts.Heavy, 16f);
            CineKit.Text3D(s, new Vector3(0f, 4.9f, wall), Vector3.forward, "AUTONOMY FOR ALL", 0.62f, new Color(0.35f, 0.9f, 1f), DeviceFonts.Display, 16f);
            CineKit.Text3D(s, new Vector3(0f, 4.05f, wall), Vector3.forward, "BORN  ·  BUILT  ·  AUGMENTED  ·  ASSEMBLED", 0.28f, new Color(0.82f, 0.87f, 0.96f), DeviceFonts.Display, 16f);
            for (int i = -1; i <= 1; i += 2)
            {
                CineKit.Box(s, new Vector3(i * 8.6f, 5f, wall), new Vector3(0.14f, 9.4f, 0.04f), CineKit.Glow(new Color(1f, 0.22f, 0.3f), 5f), shadows: false);
                CineKit.Box(s, new Vector3(i * 8.2f, 5f, wall), new Vector3(0.06f, 9.4f, 0.04f), CineKit.Glow(Color.white, 3f), shadows: false);
            }
            CineKit.Box(s, new Vector3(0f, 1.75f, 9.1f), new Vector3(0.95f, 1.1f, 0.55f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0.4f, 0.6f));
            CineKit.Box(s, new Vector3(0f, 2.12f, 8.815f), new Vector3(0.62f, 0.05f, 0.02f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 4f), shadows: false);
            CineKit.Text3D(s, new Vector3(0f, 1.85f, 8.81f), Vector3.forward, "S", 0.34f, new Color(0.35f, 0.9f, 1f), DeviceFonts.Heavy, 0.8f);
            CineKit.Box(s, new Vector3(0f, 2.45f, 9.0f), new Vector3(0.025f, 0.3f, 0.025f), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.6f), Quaternion.Euler(-28f, 0f, 0f));

            // Malik "AI" Stalbert.
            stalbertHead = P(0f, 3.0f, 9.65f);
            var stalbert = CineKit.Person(s, new Vector3(0f, 1.2f, 9.65f), 180f, new HumanLook
            {
                build = HumanBuild.Male, outfit = Outfit.Suit, scale = 1.03f, hairStyle = 2,
                skin = new Color(0.45f, 0.3f, 0.22f), hair = new Color(0.05f, 0.04f, 0.04f),
                top = new Color(0.1f, 0.11f, 0.14f), bottom = new Color(0.08f, 0.09f, 0.11f), shoes = new Color(0.03f, 0.03f, 0.03f),
                accent = new Color(0.85f, 0.65f, 0.2f),
            }, "Stalbert");
            if (stalbert != null) { stalbert.HasLookTarget = true; stalbert.LookTarget = P(0f, 1.7f, 0f); }

            // The crowd: people, Synths (pale, glowing seams) and a few Cyborgs.
            var rng = new System.Random(3026);
            float R() => (float)rng.NextDouble();
            for (int row = 0; row < 6; row++)
                for (int col = 0; col < 9; col++)
                {
                    float x = (col - 4) * 1.55f + (R() - 0.5f) * 0.7f;
                    float z = 6.2f - row * 1.45f + (R() - 0.5f) * 0.5f;
                    HumanLook look;
                    float kind = R();
                    if (kind < 0.28f) look = SynthLook(col + row * 9);
                    else
                    {
                        look = HumanFactory.RandomLook(rng, ZoneId.Downtown);
                        if (kind > 0.88f) look.glow = new Color(1f, 0.5f, 0.15f);
                    }
                    var r = CineKit.Person(s, new Vector3(x, 0f, z), (R() - 0.5f) * 24f, look, "Crowd");
                    if (r != null) { r.HasLookTarget = true; r.LookTarget = stalbertHead + new Vector3((R() - 0.5f) * 0.6f, 0f, 0f); }
                }
            // Campaign holograms over the crowd.
            // (Clear of the wall's text from the back of the hall, and of the camera's path in the last shot.)
            foreach (var (pos, size) in new[] { (new Vector3(-6.5f, 5.4f, 8.5f), 0.8f), (new Vector3(6f, 5.2f, 3.5f), 0.85f) })
            {
                CineKit.Panel(s, pos + Vector3.forward * 0.01f, new Vector2(2.8f, 0.85f) * size, Vector3.back, CineKit.Holo(new Color(0.3f, 0.85f, 1f), 0.9f));
                CineKit.Text3D(s, pos, Vector3.forward, "STALBERT 3026", 0.36f * size, Color.white, DeviceFonts.Heavy, 2.8f * size);
            }
            // Lights: a warm key and a cool rim on the speaker, coloured washes on the backdrop, the crowd lit from the
            // stage behind (rims on their heads), from both sides (magenta, cyan) and softly from the back of the hall.
            var head = new Vector3(0f, 2.95f, 9.65f);
            CineKit.SpotAt(s, new Vector3(1.5f, 7.5f, 4.5f), head, new Color(1f, 0.92f, 0.8f), 3.2f, 24f, true);
            CineKit.SpotAt(s, new Vector3(-0.6f, 5.5f, 12.6f), head + Vector3.down * 0.4f, new Color(0.55f, 0.8f, 1f), 3f, 40f);
            CineKit.SpotAt(s, new Vector3(-2.2f, 3.2f, 6.2f), head, new Color(0.4f, 0.6f, 1f), 0.7f, 30f);
            CineKit.Spot(s, new Vector3(-6f, 1.4f, 11.5f), new Vector3(0.25f, 1f, 0.45f), new Color(0.2f, 0.6f, 1f), 14f, 16f, 70f, false);
            CineKit.Spot(s, new Vector3(6f, 1.4f, 11.5f), new Vector3(-0.25f, 1f, 0.45f), new Color(1f, 0.25f, 0.45f), 14f, 16f, 70f, false);
            CineKit.SpotAt(s, new Vector3(0f, 8.5f, 12f), new Vector3(0f, 1.2f, 1.5f), new Color(0.45f, 0.7f, 1f), 1.8f, 62f);
            CineKit.SpotAt(s, new Vector3(-10f, 5f, 5f), new Vector3(-2f, 1.1f, 2f), new Color(1f, 0.3f, 0.6f), 1.1f, 55f);
            CineKit.SpotAt(s, new Vector3(10f, 5f, 5f), new Vector3(2f, 1.1f, 2f), new Color(0.3f, 0.85f, 1f), 1.1f, 55f);
            CineKit.SpotAt(s, new Vector3(0f, 6f, -10f), new Vector3(0f, 1.2f, 2f), new Color(0.4f, 0.45f, 0.75f), 0.6f, 60f);
        }

        static HumanLook SynthLook(int i) => new HumanLook
        {
            build = i % 2 == 0 ? HumanBuild.Male : HumanBuild.Female,
            outfit = Outfit.Prisoner,
            hairStyle = 2,
            skin = new Color(0.84f, 0.86f, 0.9f),
            hair = new Color(0.86f, 0.88f, 0.92f),
            top = new Color(0.9f, 0.92f, 0.95f),
            bottom = new Color(0.86f, 0.88f, 0.92f),
            shoes = new Color(0.75f, 0.77f, 0.8f),
            accent = new Color(0.3f, 0.85f, 1f),
            glow = new Color(0.3f, 0.85f, 1f),
        };

        // ================================================================== 2. The rise of HSC

        IEnumerator Hsc()
        {
            var s = NewSet("hsc");
            Stage(new Color(0.74f, 0.8f, 0.85f), new Color(0.78f, 0.84f, 0.88f), 0.03f,
                  new Color(0.7f, 0.76f, 0.82f), new Color(0.55f, 0.6f, 0.65f), new Color(0.35f, 0.37f, 0.4f));
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(70f, 0.2f, 40f), CineKit.Lit(new Color(0.84f, 0.86f, 0.89f), 0f, 0.92f), shadows: false);
            CineKit.Box(s, new Vector3(0f, 6f, 10f), new Vector3(70f, 12f, 0.4f), CineKit.Lit(new Color(0.88f, 0.9f, 0.93f), 0f, 0.4f));
            for (int z = -6; z <= 6; z += 3)
                CineKit.Box(s, new Vector3(0f, 9.5f, z), new Vector3(60f, 0.08f, 0.32f), CineKit.Glow(new Color(0.95f, 0.98f, 1f), 2.2f), shadows: false);   // high enough to clear the logo in the last shot
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(0f, 0.006f, side * 1.25f), new Vector3(70f, 0.012f, 0.07f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), shadows: false);
            const float wall = 9.78f;
            CineKit.Text3D(s, new Vector3(0f, 7.3f, wall), Vector3.forward, "HSC", 2.8f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 14f);
            CineKit.Text3D(s, new Vector3(0f, 5.25f, wall), Vector3.forward, "HUMAN  SYSTEMS  CHECK", 0.45f, new Color(0.15f, 0.2f, 0.27f), DeviceFonts.Display, 14f);
            CineKit.Text3D(s, new Vector3(0f, 4.5f, wall), Vector3.forward, "HERE FOR ALL YOUR NEEDS", 0.36f, new Color(0.1f, 0.6f, 0.85f), DeviceFonts.Display, 14f);

            // Two rows of Synths in their pods, sliding down the line.
            var line = new GameObject("Line").transform;
            line.SetParent(s, false);
            line.gameObject.AddComponent<Mover>().velocity = new Vector3(0.45f, 0f, 0f);
            var metal = CineKit.Lit(new Color(0.25f, 0.27f, 0.3f), 0.8f, 0.6f);
            var glass = CineKit.Holo(new Color(0.35f, 0.85f, 1f), 0.45f);
            var cap = CineKit.Glow(new Color(0.35f, 0.88f, 1f), 3f);
            int n = 0;
            for (int i = -10; i <= 8; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = i * 1.6f, z = side * 2.4f;
                    CineKit.Pillar(line, new Vector3(x, 0f, z), 1.05f, 0.14f, metal);
                    CineKit.Pillar(line, new Vector3(x, 0.14f, z), 0.92f, 2.15f, glass, false);
                    CineKit.Pillar(line, new Vector3(x, 2.29f, z), 1.05f, 0.12f, cap, false);
                    CineKit.Person(line, new Vector3(x, 0.14f, z), side > 0 ? 180f : 0f, SynthLook(n++), "Synth");
                }
            CineKit.Point(s, new Vector3(0f, 4f, 0f), new Color(0.95f, 0.98f, 1f), 2.4f, 26f);
            CineKit.Point(s, new Vector3(-8f, 2.5f, 0f), new Color(0.4f, 0.85f, 1f), 1.6f, 12f);
            CineKit.Point(s, new Vector3(4f, 2.5f, 0f), new Color(0.4f, 0.85f, 1f), 1.6f, 12f);

            Shot(12f, P(-13f, 1.65f, 0f), P(-4f, 1.45f, 0.5f), P(-5.5f, 1.6f, 0f), P(3f, 1.45f, 0.4f), 42f, 38f);
            Also(FadeBlack(0f, 1.3f));
            yield return Wait(1.1f);
            yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "HSC. Human Systems Check. Here for all your needs.",
                "H. S. C. Human Systems Check. Here for all your needs.");
            yield return Narrate("Under Stalbert, Human Systems Check builds Synths by the million. They work. They serve. They are everywhere.");
            // Pulling back over the pods (the camera stays above their lit caps so they don't cross the wall's words).
            Shot(9f, P(0f, 3.2f, -6f), P(0f, 5.6f, 9.7f), P(0f, 3.7f, -10f), P(0f, 5.9f, 9.7f), 36f, 46f);
            yield return Wait(1.6f);
            yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "Here for all your needs.");
            yield return Wait(1.4f);
            yield return FadeBlack(1f, 0.9f);
        }

        // ================================================================== 3. 3040: after the wars

        IEnumerator Wars()
        {
            var s = NewSet("wars");
            Stage(new Color(0.2f, 0.06f, 0.025f), new Color(0.3f, 0.095f, 0.04f), 0.028f,
                  new Color(0.44f, 0.18f, 0.09f), new Color(0.27f, 0.11f, 0.07f), new Color(0.06f, 0.035f, 0.025f), 300f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 30f), new Vector3(180f, 0.2f, 180f), CineKit.Lit(new Color(0.07f, 0.06f, 0.055f), 0f, 0.2f), shadows: false);
            var rng = new System.Random(3040);
            float R() => (float)rng.NextDouble();
            var dark = CineKit.Lit(new Color(0.08f, 0.075f, 0.07f), 0f, 0.25f);
            var concrete = CineKit.Lit(new Color(0.16f, 0.15f, 0.14f), 0f, 0.2f);
            var ember = CineKit.Glow(new Color(1f, 0.38f, 0.1f), 3f);
            // Rubble.
            for (int i = 0; i < 110; i++)
            {
                var size = new Vector3(0.2f + R() * 1.6f, 0.15f + R() * 0.9f, 0.2f + R() * 1.6f);
                var pos = new Vector3((R() - 0.5f) * 30f, size.y * 0.3f, -6f + R() * 40f);
                if (Mathf.Abs(pos.x) < 1.2f && pos.z < 6f) pos.x += Mathf.Sign(pos.x + 0.01f) * 1.5f;   // keep the camera's path clear
                CineKit.Box(s, pos, size, R() < 0.5f ? dark : concrete, Quaternion.Euler((R() - 0.5f) * 40f, R() * 360f, (R() - 0.5f) * 40f));
            }
            // Broken skyline.
            for (int i = 0; i < 20; i++)
            {
                float x = -66f + i * 7f + (R() - 0.5f) * 4f, z = 34f + R() * 28f;
                float w = 6f + R() * 7f, d = 6f + R() * 5f, h = 10f + R() * 32f;
                CineKit.Box(s, new Vector3(x, h * 0.5f, z), new Vector3(w, h, d), dark, Quaternion.Euler(0f, 0f, (R() - 0.5f) * 5f));
                for (int k = 0; k < 2; k++)
                    CineKit.Box(s, new Vector3(x + (R() - 0.5f) * w * 0.5f, h + 1f + R() * 3f, z), new Vector3(w * (0.2f + R() * 0.4f), 2f + R() * 6f, d * 0.8f), dark,
                        Quaternion.Euler((R() - 0.5f) * 20f, 0f, (R() - 0.5f) * 40f));
                for (int k = 0; k < 6; k++)
                    if (R() < 0.35f)
                        CineKit.Box(s, new Vector3(x + (R() - 0.5f) * w * 0.8f, 2f + R() * h * 0.9f, z - d * 0.5f - 0.03f), new Vector3(0.7f, 1f, 0.05f), ember, shadows: false);
            }
            foreach (var (pos, size, power) in new[]
            {
                (new Vector3(3.5f, 0f, 9f), 0.9f, 4f), (new Vector3(-4.5f, 0f, 14f), 1.2f, 5f), (new Vector3(7.5f, 0f, 18f), 1.5f, 6f),
                (new Vector3(-9f, 0f, 6f), 0.7f, 3f), (new Vector3(0.5f, 0f, 26f), 2.2f, 8f),
            })
                CineKit.Fire(s, pos, size, power);
            CineKit.Ball(s, new Vector3(-34f, 1f, 75f), 12f, CineKit.Glow(new Color(1f, 0.35f, 0.1f), 2.5f));
            CineKit.Ball(s, new Vector3(28f, 0f, 85f), 16f, CineKit.Glow(new Color(1f, 0.3f, 0.08f), 2f));
            var car = Vehicles.CarDisplay.Build(s, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.05f, 0.045f, 0.04f), 0.2f, 0.2f), false, "Burnt Car");
            LightsOff(car);
            car.transform.localPosition = new Vector3(3.2f, 0f, 9.6f);
            car.transform.localRotation = Quaternion.Euler(0f, 35f, 7f);
            // A decommissioned Synth on the ground, and a Cyborg looking for somewhere to go.
            var fallen = CineKit.Person(s, new Vector3(-2.3f, 0.04f, 6.2f), 70f, SynthLook(1), "Decommissioned Synth");
            if (fallen != null) fallen.Down = 1f;
            var cyborg = CineKit.Person(s, new Vector3(-3.4f, 0f, 11f), 90f, new HumanLook
            {
                build = HumanBuild.Male, outfit = Outfit.Jacket, hairStyle = 2,
                skin = new Color(0.55f, 0.42f, 0.34f), hair = new Color(0.1f, 0.08f, 0.07f),
                top = new Color(0.2f, 0.18f, 0.16f), bottom = new Color(0.12f, 0.12f, 0.13f), shoes = new Color(0.05f, 0.05f, 0.05f),
                accent = new Color(1f, 0.5f, 0.15f), glow = new Color(1f, 0.5f, 0.15f),
            }, "Wandering Cyborg");
            Transform walker = cyborg != null ? cyborg.Root : null;
            // The burning skyline lights the field from far off; a little cold light from behind the camera.
            CineKit.SpotAt(s, new Vector3(0f, 30f, 64f), new Vector3(0f, 0f, 12f), new Color(1f, 0.45f, 0.2f), 0.5f, 60f);
            CineKit.SpotAt(s, new Vector3(-5f, 9f, -10f), new Vector3(-1f, 1f, 10f), new Color(0.35f, 0.4f, 0.6f), 0.35f, 50f);
            if (walker != null) CineKit.PointAt(walker, new Vector3(0.9f, 2f, 1.2f), new Color(1f, 0.5f, 0.2f), 1.1f, 1.6f);   // firelight on his face

            Shot(15f, P(0f, 1.1f, -5f), P(0f, 3f, 22f), P(0.5f, 1.8f, 4f), P(0f, 4.5f, 26f), 42f, 38f);
            Also(FadeBlack(0f, 1.6f));
            Also(TitleCard("3040", "AFTER THE WARS", 0.9f, 4f));
            yield return Wait(5.3f);
            yield return Narrate("Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.",
                "Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.");
            if (walker != null && cyborg != null)
            {
                walker.gameObject.AddComponent<Mover>().velocity = walker.forward * 0.9f;
                cyborg.MoveSpeed = 0.9f;
                ShotF(14f, t =>
                {
                    var c = walker != null ? walker.position : P(0f, 0f, 11f);
                    var p = c + new Vector3(Mathf.Lerp(3.2f, 1.6f, t), 1.5f, -3.6f);
                    return (p, Look(p, c + Vector3.up * 1.3f), 38f);
                });
            }
            yield return Narrate("Synths were hunted for acting too human. Cyborgs became relics of a war no one wanted to remember. Some were shut down. The rest still wander, looking for a purpose.");
            yield return FadeBlack(1f, 0.9f);
        }

        // ================================================================== 4. Helix City (the real city)

        IEnumerator City()
        {
            ClearSet();
            CityLook();
            FindSlumsStreet(out var a, out var b);
            var dir = (b - a).normalized;
            ShotF(18f, t =>
            {
                var p = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Lerp(34f, 19f, t);
                var look = p + dir * 40f + Vector3.down * Mathf.Lerp(17f, 9f, t);
                return (p, Look(p, look), 52f);
            });
            Also(FadeBlack(0f, 1.6f));
            Also(TitleCard("HELIX CITY", "THE SLUMS", 1.1f, 4.4f));
            yield return Wait(5.6f);
            yield return Narrate("Helix City. The Slums. Packed, neglected, dangerous. Poverty, crime, and whatever gets you through the night.");
            yield return Narrate("You were born here. You raised your daughter here.");
            yield return Wait(1f);
            yield return FadeBlack(1f, 0.9f);
        }

        /// <summary>A stretch of street down the middle of the Slums (or near the player if the city has no districts).</summary>
        static void FindSlumsStreet(out Vector3 a, out Vector3 b) => FindZoneStreet(ZoneId.Slums, out a, out b);

        /// <summary>A straight street down the middle of a district's biggest rectangle (or near the player without districts).</summary>
        static void FindZoneStreet(ZoneId zone, out Vector3 a, out Vector3 b)
        {
            var player = CityPlayerSpawner.Player;
            var c = player != null ? player.transform.position : Vector3.zero;
            a = c + new Vector3(0f, 0f, -60f);
            b = c + new Vector3(0f, 0f, 60f);
            if (CityZones.HasLayout && CityZones.Pitch > 1f)
            {
                Rect best = default;
                bool found = false;
                foreach (var (z, rect) in CityZones.Regions)
                    if (z == zone && rect.width * rect.height > best.width * best.height) { best = rect; found = true; }
                if (found)
                {
                    var o = CityZones.Origin;
                    float pitch = CityZones.Pitch;
                    if (best.height >= best.width)
                    {
                        float x = o.x + Mathf.Round((best.center.x - o.x) / pitch) * pitch;
                        float len = Mathf.Min(best.height * 0.8f, 170f);
                        a = new Vector3(x, 0f, best.center.y - len * 0.5f);
                        b = new Vector3(x, 0f, best.center.y + len * 0.5f);
                    }
                    else
                    {
                        float z = o.y + Mathf.Round((best.center.y - o.y) / pitch) * pitch;
                        float len = Mathf.Min(best.width * 0.8f, 170f);
                        a = new Vector3(best.center.x - len * 0.5f, 0f, z);
                        b = new Vector3(best.center.x + len * 0.5f, 0f, z);
                    }
                }
            }
            float y = c.y;
            if (Physics.Raycast(new Vector3(a.x, 900f, a.z), Vector3.down, out var hit, 1500f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            a.y = b.y = y;
        }

        // ================================================================== 5. The crash

        IEnumerator Crash()
        {
            var s = NewSet("crash");
            Stage(new Color(0.006f, 0.008f, 0.014f), new Color(0.015f, 0.02f, 0.03f), 0.04f,
                  new Color(0.06f, 0.07f, 0.1f), new Color(0.04f, 0.04f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
            CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 400f), CineKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0f, 0.6f), shadows: false);
            var paint = CineKit.Glow(new Color(0.9f, 0.88f, 0.8f), 1.2f);
            for (int side = -1; side <= 1; side += 2)
                CineKit.Box(s, new Vector3(side * 3.7f, 0.004f, 0f), new Vector3(0.12f, 0.01f, 400f), paint, shadows: false);
            // The world rushes past; the car stands still.
            const float speed = 24f;
            for (int i = 0; i < 30; i++)
            {
                var dash = CineKit.Box(s, new Vector3(-1.85f, 0.006f, -100f + i * 8f), new Vector3(0.13f, 0.01f, 3f), paint, shadows: false);
                Rush(dash.transform, speed);
            }
            var lampMat = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f);
            var bulb = CineKit.Glow(new Color(1f, 0.75f, 0.45f), 5f);
            for (int i = 0; i < 10; i++)
            {
                var lamp = new GameObject("Lamp").transform;
                lamp.SetParent(s, false);
                float side = i % 2 == 0 ? 1f : -1f;
                lamp.localPosition = new Vector3(side * 5.4f, 0f, -100f + i * 24f);
                CineKit.Pillar(lamp, Vector3.zero, 0.16f, 7f, lampMat);
                CineKit.Box(lamp, new Vector3(-side * 0.8f, 7f, 0f), new Vector3(1.7f, 0.1f, 0.12f), lampMat);
                CineKit.Box(lamp, new Vector3(-side * 1.5f, 6.92f, 0f), new Vector3(0.5f, 0.06f, 0.22f), bulb, shadows: false);
                CineKit.PointAt(lamp, new Vector3(-side * 1.5f, 6.6f, 0f), new Color(1f, 0.75f, 0.45f), 0.7f, 6.5f);   // sweeps over the car as it passes
                Rush(lamp, speed);
            }

            // The car: you driving, your daughter beside you holding her bear.
            CityRuntimeMaterials.Ensure();
            var carPaint = CityRuntimeMaterials.Paints != null && CityRuntimeMaterials.Paints.Length > 0 ? CityRuntimeMaterials.Paints[0] : CineKit.Lit(new Color(0.3f, 0.05f, 0.06f), 0.5f, 0.8f);
            var carGo = Vehicles.CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, carPaint, "Family Car");
            var car = carGo.transform;
            var model = CityCarFactory.GetFilm(CityCarFactory.Kind.Sedan);
            Vector3 seat0 = model != null && model.seats != null && model.seats.Length > 0 ? model.seats[0] : new Vector3(-0.38f, 0.55f, 0.1f);
            Vector3 seat1 = model != null && model.seats != null && model.seats.Length > 1 ? model.seats[1] : new Vector3(0.38f, 0.55f, 0.1f);
            // You, before HSC rebuilt you: a man in a suit and a blue tie.
            var hero = HumanDad(car, seat0, 0f, "You");
            if (hero != null)
            {
                hero.Root.localPosition = seat0 - Vector3.up * hero.HipHeight;
                hero.Sit = 1f;
                hero.HasLookTarget = true;
                hero.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
            }
            // She sits on a booster seat (or the dashboard and the seat back would hide her).
            const float booster = 0.2f;
            seat1 += Vector3.up * booster;
            CineKit.Box(car, seat1 + new Vector3(0f, -booster * 0.5f - 0.02f, 0.04f), new Vector3(0.4f, booster, 0.42f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0f, 0.3f));
            var girl = Girl(car, seat1, 0f, true);
            Vector3 girlHead = car.TransformPoint(seat1 + new Vector3(0f, 0.5f, 0f));
            if (girl != null)
            {
                girl.Root.localPosition = seat1 - Vector3.up * girl.HipHeight;
                girl.Sit = 1f;
                girl.HasLookTarget = true;
                girl.LookTarget = car.TransformPoint(seat0 + new Vector3(0f, 0.65f, 0f));
                if (girl.Head != null) girlHead = girl.Head.position;
            }
            CineKit.TeddyBear(car, seat1 + new Vector3(0f, 0.08f, 0.24f), Quaternion.Euler(-10f, 180f, 0f), 0.22f);   // in her arms
            // The dashboard's glow on your faces, and a little light from the screens below.
            var faces = (seat0 + seat1) * 0.5f + new Vector3(0f, 0.7f, 0f);
            CineKit.SpotAt(car, new Vector3(0f, 0.98f, 0.55f), faces, new Color(0.4f, 0.8f, 1f), 1.5f, 110f);
            CineKit.PointAt(car, new Vector3(0f, 1.05f, 0.55f), new Color(0.4f, 0.8f, 1f), 0.6f, 0.7f);
            CineKit.PointAt(car, new Vector3(0f, 1.18f, -0.35f), new Color(1f, 0.82f, 0.62f), 0.3f, 1.1f);   // the dome light, low
            for (int side = -1; side <= 1; side += 2)
                CineKit.Spot(car, new Vector3(side * 0.6f, 0.72f, 2.2f), new Vector3(0f, -0.07f, 1f), new Color(1f, 0.95f, 0.85f), 7f, 45f, 50f, false);
            var road = s.gameObject.AddComponent<AudioSource>();
            road.clip = CineKit.Road;
            road.loop = true;
            road.spatialBlend = 0f;
            road.volume = 0.3f;
            road.Play();

            // In through the windshield: the two of you, side by side.
            var mid = (seat0 + seat1 - Vector3.up * booster) * 0.5f;   // between the front seats (without her booster)
            Shot(9.5f, car.TransformPoint(mid + new Vector3(0.15f, 0.8f, 2.75f)), car.TransformPoint(mid + new Vector3(-0.05f, 0.55f, 0f)),
                       car.TransformPoint(mid + new Vector3(0.05f, 0.76f, 2.35f)), car.TransformPoint(mid + new Vector3(-0.1f, 0.55f, 0f)), 36f, 32f);
            _shake = 0.12f;
            Also(FadeBlack(0f, 1.6f));
            yield return Wait(1.4f);
            yield return Narrate("One night, on the way home...");
            yield return Wait(1.2f);
            if (hero != null) hero.LookTarget = girlHead;
            yield return Wait(1.6f);
            if (hero != null) hero.LookTarget = car.TransformPoint(0f, 1.2f, 30f);

            // Headlights out of nowhere, from the right: from the back seat, between the two of you.
            Shot(4f, car.TransformPoint(mid + new Vector3(0.02f, 0.8f, -1.05f)), car.TransformPoint(1.4f, 1.0f, 7f),
                     car.TransformPoint(mid + new Vector3(0.04f, 0.78f, -0.9f)), car.TransformPoint(1.6f, 1.0f, 6f), 50f, 46f);
            var truck = new GameObject("Oncoming").transform;
            truck.SetParent(s, false);
            var beam = CineKit.Spot(truck, Vector3.zero, new Vector3(-1f, -0.05f, -2f), new Color(1f, 0.97f, 0.9f), 2f, 60f, 60f, false);
            for (int side = -1; side <= 1; side += 2)
                CineKit.Ball(truck, new Vector3(side * 0.9f, 0f, 0f), 0.4f, CineKit.Glow(new Color(1f, 0.97f, 0.9f), 10f));
            Also(Approach(truck, beam, new Vector3(18f, 1.3f, 36f), new Vector3(2.2f, 1.3f, 3f), 3.1f));
            Sfx(CineKit.Horn, 0.7f);
            yield return Wait(3.0f);
            _flash = 1.4f;
            _shake = 1.6f;
            Sfx(CineKit.Crash, 1f);
            road.Stop();
            yield return Wait(0.3f);
            yield return FadeBlack(1f, 0.35f);
            _shake = 0f;
            yield return Wait(1.8f);

            // After: the wreck, you on the road, and her bear burning.
            s = NewSet("crash-after");
            Stage(new Color(0.012f, 0.01f, 0.01f), new Color(0.06f, 0.03f, 0.02f), 0.04f,
                  new Color(0.15f, 0.12f, 0.12f), new Color(0.1f, 0.07f, 0.06f), new Color(0.03f, 0.022f, 0.016f));
            CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 60f), CineKit.Lit(new Color(0.035f, 0.035f, 0.04f), 0f, 0.7f), shadows: false);
            for (int i = 0; i < 6; i++)
                CineKit.Box(s, new Vector3(-1.85f, 0.006f, -10f + i * 8f), new Vector3(0.13f, 0.01f, 3f), paint, shadows: false);
            var wreck = Vehicles.CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.08f, 0.03f, 0.03f), 0.3f, 0.3f), "Wreck");
            LightsOff(wreck);
            wreck.transform.localPosition = new Vector3(2.4f, 0.92f, 5.2f);
            wreck.transform.localRotation = Quaternion.Euler(0f, 28f, 92f);
            CineKit.Box(s, new Vector3(6.2f, 1.6f, 9.5f), new Vector3(2.6f, 3.2f, 8f), CineKit.Lit(new Color(0.06f, 0.06f, 0.065f), 0.4f, 0.4f), Quaternion.Euler(0f, 22f, 0f));
            CineKit.Ball(s, new Vector3(5.4f, 0.9f, 5.7f), 0.3f, CineKit.Glow(new Color(1f, 0.95f, 0.85f), 6f));
            CineKit.Fire(s, new Vector3(2.6f, 0f, 4.2f), 1.3f, 5f);
            CineKit.Fire(s, new Vector3(1.3f, 0f, 6.1f), 0.8f, 3f);
            CineKit.Fire(s, new Vector3(2.4f, 1.7f, 5.3f), 0.9f, 3f);
            var rng = new System.Random(7);
            for (int i = 0; i < 40; i++)
            {
                float r = (float)rng.NextDouble();
                var pos = new Vector3(-2f + (float)rng.NextDouble() * 7f, 0.02f, -0.5f + (float)rng.NextDouble() * 9f);
                CineKit.Box(s, pos, Vector3.one * (0.04f + r * 0.18f), r < 0.4f ? CineKit.Lit(new Color(0.5f, 0.6f, 0.65f), 0.6f, 0.95f) : CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.4f),
                    Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, 0f), false);
            }
            var down = HumanDad(s, new Vector3(-1.5f, 0f, 3.4f), 120f, "You (down)");
            if (down != null) down.Down = 1f;
            // The burning car lights you from one side, a broken street lamp from above.
            CineKit.SpotAt(s, new Vector3(0.8f, 2.2f, 4.6f), new Vector3(-1.4f, 0.2f, 3.2f), new Color(1f, 0.55f, 0.25f), 2.6f, 40f, true);
            CineKit.Fire(s, new Vector3(-0.55f, 0f, 4.1f), 0.35f, 0.9f);   // burning debris beside you
            CineKit.PointAt(s, new Vector3(-0.9f, 0.45f, 3.9f), new Color(1f, 0.58f, 0.3f), 0.9f, 2.4f);
            CineKit.SpotAt(s, new Vector3(0.6f, 3.2f, 1.6f), new Vector3(-1.4f, 0.15f, 3.3f), new Color(0.7f, 0.78f, 1f), 1.3f, 30f, true);   // the street lamp on your face side
            CineKit.SpotAt(s, new Vector3(-3.2f, 6.5f, 1.2f), new Vector3(-0.6f, 0.1f, 2.2f), new Color(0.75f, 0.8f, 1f), 0.8f, 40f, true);
            CineKit.Pillar(s, new Vector3(-4.2f, 0f, 1.6f), 0.16f, 6.6f, CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f));
            CineKit.TeddyBear(s, new Vector3(0.25f, 0.05f, 0.45f), Quaternion.Euler(-78f, 25f, 0f), 0.26f);
            CineKit.Fire(s, new Vector3(0.3f, 0.06f, 0.52f), 0.14f, 0.2f);
            CineKit.SpotAt(s, new Vector3(-3f, 9f, -2f), new Vector3(0f, 0f, 3f), new Color(0.3f, 0.4f, 0.6f), 0.6f, 60f, true);
            CineKit.SpotAt(s, new Vector3(1.4f, 1.6f, -0.6f), new Vector3(0.25f, 0.08f, 0.45f), new Color(1f, 0.8f, 0.6f), 1.2f, 20f);   // the bear

            // From her burning bear, back and up to the wreck and you on the road.
            Shot(11f, P(0.95f, 0.2f, -0.95f), P(0.25f, 0.1f, 0.45f), P(1.7f, 1.35f, -3.0f), P(-0.3f, 0.4f, 3.1f), 28f, 42f);
            yield return FadeBlack(0f, 2.4f);
            yield return Narrate("No medical card. No insurance. No ambulance was ever coming.");
            // Low, by the fire, on you.
            var downAt = down != null && down.Root != null ? (HeadOf(down, P(-1.5f, 0.2f, 3.4f)) + down.Root.position) * 0.5f + Vector3.up * 0.1f : P(-1.2f, 0.25f, 3.3f);
            Shot(8f, downAt + new Vector3(1.45f, 0.85f, -1.25f), downAt, downAt + new Vector3(1.15f, 0.7f, -1.0f), downAt, 40f, 36f);
            yield return Narrate("By the time anyone got you to a hospital, there wasn't much of you left.");
            yield return Wait(0.8f);
            yield return FadeBlack(1f, 1f);
        }

        /// <summary>A dead car: headlights, tail lights, indicators and the dashboard screen off.</summary>
        static void LightsOff(GameObject car)
        {
            foreach (var r in car.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    Material to = m == CityRuntimeMaterials.HeadlightOn ? CityRuntimeMaterials.HeadlightOff
                        : m == CityRuntimeMaterials.TailOn ? CityRuntimeMaterials.TailOff
                        : m == CityRuntimeMaterials.Indicator || m == CityRuntimeMaterials.DashScreen ? CityRuntimeMaterials.TrimBlack
                        : null;
                    if (to != null) { ms[i] = to; changed = true; }
                }
                if (changed) r.sharedMaterials = ms;
            }
        }

        static HumanLook DaughterLook() => new HumanLook
        {
            build = HumanBuild.Female, outfit = Outfit.Dress, hairStyle = 1,
            skin = new Color(0.78f, 0.58f, 0.45f), hair = new Color(0.22f, 0.13f, 0.07f),
            top = new Color(0.95f, 0.72f, 0.3f), bottom = new Color(0.95f, 0.72f, 0.3f), shoes = new Color(0.9f, 0.9f, 0.92f),
            accent = new Color(1f, 0.45f, 0.6f),
        };

        /// <summary>Makes something rush towards and past the camera (the car stands still, the road moves).</summary>
        static void Rush(Transform t, float speed)
        {
            var m = t.gameObject.AddComponent<Mover>();
            m.velocity = new Vector3(0f, 0f, -speed);
            m.wrapMin = -100f;
            m.wrapSpan = 240f;
        }

        IEnumerator Approach(Transform t, Light beam, Vector3 from, Vector3 to, float seconds)
        {
            for (float k = 0f; k < seconds; k += Time.unscaledDeltaTime)
            {
                if (t == null) yield break;
                float e = k / seconds;
                e *= e;
                t.localPosition = Vector3.Lerp(from, to, e);
                t.localRotation = Quaternion.LookRotation((to - from).normalized, Vector3.up);
                if (beam != null) beam.intensity = Mathf.Lerp(2f, 40f, e);
                yield return null;
            }
        }

        // ================================================================== 6. The operating room

        IEnumerator Surgery()
        {
            var s = NewSet("surgery");
            Stage(new Color(0.03f, 0.06f, 0.065f), new Color(0.05f, 0.09f, 0.1f), 0.02f,
                  new Color(0.3f, 0.4f, 0.41f), new Color(0.2f, 0.27f, 0.28f), new Color(0.07f, 0.09f, 0.09f));
            var tile = CineKit.Lit(new Color(0.4f, 0.5f, 0.5f), 0f, 0.85f);
            var wallM = CineKit.Lit(new Color(0.46f, 0.56f, 0.56f), 0f, 0.45f);
            var steel = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
            var dark = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.3f, 0.6f);
            var cyan = new Color(0.3f, 0.9f, 0.95f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(12f, 0.2f, 12f), tile, shadows: false);
            CineKit.Box(s, new Vector3(0f, 3.45f, 0f), new Vector3(12f, 0.1f, 12f), CineKit.Lit(new Color(0.2f, 0.24f, 0.25f)), shadows: false);
            CineKit.Box(s, new Vector3(0f, 1.7f, -5f), new Vector3(12f, 3.4f, 0.2f), wallM);
            CineKit.Box(s, new Vector3(0f, 1.7f, 5f), new Vector3(12f, 3.4f, 0.2f), wallM);
            CineKit.Box(s, new Vector3(-5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f), wallM);
            CineKit.Box(s, new Vector3(5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f), wallM);
            foreach (var (pos, size) in new[]
            {
                (new Vector3(0f, 2.6f, -4.88f), new Vector3(9.6f, 0.04f, 0.03f)), (new Vector3(0f, 2.6f, 4.88f), new Vector3(9.6f, 0.04f, 0.03f)),
                (new Vector3(-4.88f, 2.6f, 0f), new Vector3(0.03f, 0.04f, 9.6f)), (new Vector3(4.88f, 2.6f, 0f), new Vector3(0.03f, 0.04f, 9.6f)),
            })
                CineKit.Box(s, pos, size, CineKit.Glow(cyan, 3f), shadows: false);
            CineKit.Text3D(s, new Vector3(0f, 2.95f, -4.88f), Vector3.back, "HSC MEDICAL  //  OR-3", 0.2f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);

            // The table and you on it.
            CineKit.Pillar(s, Vector3.zero, 0.45f, 0.8f, steel);
            CineKit.Box(s, new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.1f, 2.1f), dark);
            CineKit.Box(s, new Vector3(0f, 0.935f, 0f), new Vector3(0.7f, 0.05f, 2.0f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
            var patient = CineKit.Hero(s, new Vector3(0f, 0.96f, 0.95f), 0f, _hero, "Patient");
            if (patient != null) patient.Down = 1f;
            // Surgical lamp and the machine's arms.
            CineKit.Box(s, new Vector3(0f, 3.05f, -0.1f), new Vector3(0.08f, 0.8f, 0.08f), steel);
            CineKit.Pillar(s, new Vector3(0f, 2.6f, -0.1f), 1.0f, 0.14f, steel);
            CineKit.Pillar(s, new Vector3(0f, 2.585f, -0.1f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f), 4f), false);
            CineKit.Spot(s, new Vector3(0f, 2.55f, -0.1f), new Vector3(0f, -1f, 0.05f), new Color(1f, 0.98f, 0.94f), 10f, 5f, 58f, true);
            var laser = CineKit.Glow(new Color(1f, 0.15f, 0.12f), 8f);
            var headPos = new Vector3(0f, 1.05f, -0.62f);
            for (int side = -1; side <= 1; side += 2)
            {
                var b0 = new Vector3(side * 0.95f, 3.4f, -0.5f);
                var b1 = new Vector3(side * 0.8f, 2.35f, -0.4f);
                var b2 = new Vector3(side * 0.28f, 1.42f, -0.62f);
                Segment(s, b0, b1, 0.1f, steel);
                Segment(s, b1, b2, 0.07f, steel);
                CineKit.Ball(s, b1, 0.14f, dark);
                CineKit.Ball(s, b2, 0.05f, laser);
                Segment(s, b2, headPos, 0.006f, laser, false);
            }
            // Monitors: your record, and another.
            var mon1 = Monitor(s, new Vector3(-1.55f, 0f, -0.7f), new Vector3(0.75f, 0f, 0.66f),
                "<b>HSC MEDICAL // RECORD HSC-MED-0001</b>\nATTENDING   DR. KALISKY\nPATIENT   UNKNOWN\nAGE / SEX   UNKNOWN\nPROCEDURE   EMERGENCY CYBERNETIC RECONSTRUCTION\nCOMPATIBILITY   <color=#ffcc55>PARTIAL</color>\nSTATUS   <color=#ff5566>CRITICAL</color>",
                cyan, false);
            var mon2Normal = new Vector3(-0.5f, 0f, 0.87f);
            var mon2 = Monitor(s, new Vector3(2.0f, 0f, -1.2f), mon2Normal,
                "<b>HSC MEDICAL // RECORD HSC-MED-0002</b>\nPATIENT   [REDACTED]\nSEX   F      AGE   [REDACTED]\nPROCEDURE   EMERGENCY CYBERNETIC RECONSTRUCTION\nCOMPATIBILITY   <color=#66ff99>PERFECT</color>\nSTATUS   STABLE\n<color=#ff4455>TOHRA AUTHORIZED</color>",
                new Color(1f, 0.6f, 0.35f), true);
            // Dr. Kalisky and the nurse.
            var docLook = HumanFactory.Staff(Outfit.Doctor, 7);
            docLook.build = HumanBuild.Male;
            docLook.hairStyle = 0;
            docLook.hair = new Color(0.55f, 0.55f, 0.56f);
            var doctor = CineKit.Person(s, new Vector3(0.82f, 0f, 0.05f), -90f, docLook, "Dr. Kalisky");   // beside you, clear of the arms
            var chest = P(0f, 1.05f, -0.3f);
            if (doctor != null) { doctor.HasLookTarget = true; doctor.LookTarget = chest; }
            var nurseLook = HumanFactory.Staff(Outfit.Nurse, 11);
            nurseLook.build = HumanBuild.Female;
            var nurse = CineKit.Person(s, new Vector3(-0.8f, 0f, 0.95f), 140f, nurseLook, "Nurse");
            if (nurse != null) { nurse.HasLookTarget = true; nurse.LookTarget = chest; }
            CineKit.PointAt(s, new Vector3(0f, 3.1f, 1.5f), new Color(0.6f, 0.9f, 0.9f), 0.45f, 2.5f);
            CineKit.SpotAt(s, new Vector3(-0.6f, 2.7f, 0.9f), new Vector3(0.82f, 1.65f, 0.05f), new Color(0.85f, 0.97f, 1f), 1.4f, 30f);   // the doctor's face
            CineKit.SpotAt(s, new Vector3(0.6f, 2.7f, -0.4f), new Vector3(-0.8f, 1.55f, 0.95f), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);  // the nurse's
            CineKit.PointAt(s, new Vector3(-1.3f, 1.4f, -0.4f), cyan, 0.6f, 0.8f);
            CineKit.PointAt(s, new Vector3(1.6f, 1.4f, -0.9f), new Color(1f, 0.4f, 0.3f), 0.5f, 0.8f);
            Also(Beeps(0.82f));

            // A slow arc from the foot of the table (below the lamp, clear of the staff).
            var c = P(0f, 1.15f, -0.25f);
            ShotF(13f, t =>
            {
                float a = Mathf.Lerp(-12f, 38f, t) * Mathf.Deg2Rad;
                var p = c + new Vector3(Mathf.Sin(a) * 2.5f, 1.05f, Mathf.Cos(a) * 2.5f + 0.2f);
                return (p, Look(p, c), 46f);
            });
            Also(FadeBlack(0f, 1.3f));
            yield return Wait(1.2f);
            yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "Front half burned. Skull fractured. Retinas seared. They'll have to come out.");
            yield return Say(VoiceCast.Nurse, "Nurse", CNurse, "No identification, doctor. Everything burned in the crash.");
            var m1 = mon1.position + Vector3.up * 1.45f;
            var n1 = new Vector3(0.75f, 0f, 0.66f).normalized;
            MonitorShot(7.5f, mon1, n1);
            yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "The brain is intact. That's all we need. Prepare for emergency cybernetic reconstruction.");
            yield return Say(VoiceCast.Nurse, "Nurse", CNurse, "Compatibility is only partial.");
            var docHead = HeadOf(doctor, P(0.82f, 1.7f, 0.05f));
            Close(7f, docHead, Vector3.left, 1.05f, 0.4f, 32f);   // from across the table, in front of him
            yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "Partial will have to do. Begin.");
            var m2 = mon2.position + Vector3.up * 1.45f;
            var n2 = mon2Normal.normalized;
            MonitorShot(3.4f, mon2, n2);
            yield return Wait(3.2f);
            // The arms come down: the whole table from its foot.
            Shot(4f, P(1.5f, 2.3f, 2.6f), P(0f, 1.1f, -0.35f), P(1.2f, 2.15f, 2.1f), P(0f, 1.1f, -0.35f), 40f, 36f);
            _flash = 0.5f;
            yield return Wait(2.2f);
            yield return FadeBlack(1f, 1f);
        }

        /// <summary>A beam between two points (robot arms, lasers).</summary>
        static void Segment(Transform parent, Vector3 a, Vector3 b, float thickness, Material m, bool shadows = true)
        {
            var d = b - a;
            CineKit.Box(parent, (a + b) * 0.5f, new Vector3(thickness, thickness, d.magnitude), m, Quaternion.LookRotation(d.normalized, Vector3.up), shadows);
        }

        /// <summary>A monitor on a stand, its screen facing <paramref name="normal"/>.</summary>
        static Transform Monitor(Transform parent, Vector3 basePos, Vector3 normal, string text, Color color, bool glitch)
        {
            var stand = new GameObject("Monitor").transform;
            stand.SetParent(parent, false);
            stand.localPosition = basePos;
            var steel = CineKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.9f, 0.6f);
            CineKit.Pillar(stand, Vector3.zero, 0.06f, 1.15f, steel);
            CineKit.Pillar(stand, Vector3.zero, 0.45f, 0.04f, steel);
            var scr = new GameObject("Screen").transform;
            scr.SetParent(stand, false);
            scr.localPosition = new Vector3(0f, 1.45f, 0f);
            scr.localRotation = Quaternion.LookRotation(-normal.normalized, Vector3.up);
            CineKit.Box(scr, new Vector3(0f, 0f, 0.03f), new Vector3(0.98f, 0.64f, 0.05f), CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.4f, 0.6f));
            CineKit.Panel(scr, new Vector3(0f, 0f, 0.002f), new Vector2(0.92f, 0.58f), Vector3.back, CineKit.Glow(color * 0.12f, 1f));
            var t = CineKit.Text3D(scr, new Vector3(0f, 0.03f, -0.002f), Vector3.forward, text, 0.036f, color, DeviceFonts.Display, 0.86f, TextAnchor.UpperLeft, 11);
            var blip = CineKit.Box(scr, new Vector3(-0.4f, -0.23f, -0.003f), new Vector3(0.03f, 0.03f, 0.002f), CineKit.Glow(new Color(0.3f, 1f, 0.5f), 5f), shadows: false);
            var mv = blip.AddComponent<Mover>();
            mv.velocity = new Vector3(0.3f, 0f, 0f);
            mv.wrapAxis = 0;
            mv.wrapMin = -0.42f;
            mv.wrapSpan = 0.84f;
            if (glitch) t.gameObject.AddComponent<Glitch>().text = t;
            return stand;
        }

        IEnumerator Beeps(float every)
        {
            while (true)
            {
                Sfx(CineKit.Beep, 0.5f);
                for (float t = 0f; t < every; t += Time.unscaledDeltaTime) yield return null;
            }
        }

        // ================================================================== 7. The bill and the Collector

        IEnumerator Debt()
        {
            var s = NewSet("debt");
            Stage(new Color(0.012f, 0.004f, 0.008f), new Color(0.05f, 0.01f, 0.015f), 0.03f,
                  new Color(0.12f, 0.08f, 0.1f), new Color(0.07f, 0.045f, 0.055f), new Color(0.015f, 0.012f, 0.012f));
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(40f, 0.2f, 40f), CineKit.Lit(new Color(0.02f, 0.02f, 0.025f), 0.25f, 0.6f), shadows: false);
            var red = new Color(1f, 0.22f, 0.28f);
            var inv = new GameObject("Invoice").transform;
            inv.SetParent(s, false);
            inv.localPosition = new Vector3(0f, 2.3f, 4.2f);
            const float invW = 5.6f, invH = 3.0f, textW = 5.3f;
            CineKit.Panel(inv, new Vector3(0f, 0f, 0.01f), new Vector2(invW, invH), Vector3.back, CineKit.Holo(red, 1.0f));
            var edge = CineKit.Glow(red, 5f);
            CineKit.Box(inv, new Vector3(0f, invH * 0.5f, 0f), new Vector3(invW, 0.025f, 0.01f), edge, shadows: false);
            CineKit.Box(inv, new Vector3(0f, -invH * 0.5f, 0f), new Vector3(invW, 0.025f, 0.01f), edge, shadows: false);
            CineKit.Box(inv, new Vector3(-invW * 0.5f, 0f, 0f), new Vector3(0.025f, invH, 0.01f), edge, shadows: false);
            CineKit.Box(inv, new Vector3(invW * 0.5f, 0f, 0f), new Vector3(0.025f, invH, 0.01f), edge, shadows: false);
            var white = new Color(1f, 0.88f, 0.9f);
            CineKit.Text3D(inv, new Vector3(0f, 1.15f, -0.01f), Vector3.forward, "HSC MEDICAL BILLING", 0.2f, white, DeviceFonts.Display, textW);
            CineKit.Text3D(inv, new Vector3(0f, 0.82f, -0.01f), Vector3.forward, "PATIENT  HSC-MED-0001   //   EMERGENCY CYBERNETIC RECONSTRUCTION", 0.1f, white, DeviceFonts.Display, textW);
            CineKit.Text3D(inv, new Vector3(0f, 0.5f, -0.01f), Vector3.forward, "BALANCE DUE", 0.16f, red, DeviceFonts.Display, textW);
            CineKit.Text3D(inv, new Vector3(0f, -0.05f, -0.01f), Vector3.forward, "$100,000,000", 0.48f, new Color(1f, 0.4f, 0.45f), DeviceFonts.Heavy, textW);
            CineKit.Text3D(inv, new Vector3(0f, -0.75f, -0.01f), Vector3.forward, "PAYMENT PLAN:  INDENTURED SERVICE", 0.12f, white, DeviceFonts.Display, textW);
            CineKit.Text3D(inv, new Vector3(0f, -1.08f, -0.01f), Vector3.forward, "HSC. HERE FOR ALL YOUR NEEDS.", 0.1f, red, DeviceFonts.Display, textW);
            CineKit.PointAt(s, new Vector3(0f, 2.2f, 3.5f), new Color(1f, 0.15f, 0.2f), 0.9f, 3.5f);   // the bill glows on the two of you

            var colPos = new Vector3(0.85f, 0f, 1.7f);
            var heroPos = new Vector3(-0.6f, 0f, -0.3f);
            var toHero = heroPos - colPos;
            float colYaw = Mathf.Atan2(toHero.x, toHero.z) * Mathf.Rad2Deg;
            float heroYaw = Mathf.Atan2(-toHero.x, -toHero.z) * Mathf.Rad2Deg;
            var collector = CineKit.Person(s, colPos, colYaw, new HumanLook
            {
                build = HumanBuild.Male, outfit = Outfit.Coat, scale = 1.06f, hairStyle = 0,
                skin = new Color(0.62f, 0.46f, 0.36f), hair = new Color(0.04f, 0.035f, 0.035f),
                top = new Color(0.05f, 0.05f, 0.06f), bottom = new Color(0.04f, 0.04f, 0.05f), shoes = new Color(0.02f, 0.02f, 0.02f),
                accent = new Color(0.8f, 0.1f, 0.15f), glow = new Color(0.7f, 0.06f, 0.12f),
            }, "The Collector");
            var hero = CineKit.Hero(s, heroPos, heroYaw, _hero);
            var colHead = P(colPos.x, 1.84f, colPos.z);
            var heroHead = P(heroPos.x, (_hero != null ? _hero.eyeHeight : 1.65f) + 0.05f, heroPos.z);
            if (collector != null) { collector.HasLookTarget = true; collector.LookTarget = heroHead; }
            if (hero != null) { hero.HasLookTarget = true; hero.LookTarget = colHead; }
            var d = (colHead - heroHead);
            d.y = 0f;
            d.Normalize();
            var right = Vector3.Cross(Vector3.up, d);
            // A cold key on each face, from the side the other one's camera sits on.
            var colHeadL = new Vector3(colPos.x, 1.84f, colPos.z);
            var heroHeadL = heroHead - s.position;
            CineKit.SpotAt(s, new Vector3(-2.2f, 3.6f, -0.6f), colHeadL, new Color(0.75f, 0.8f, 1f), 1.6f, 32f, true);
            CineKit.SpotAt(s, new Vector3(1.9f, 3.4f, -2.6f), heroHeadL, new Color(0.9f, 0.86f, 0.95f), 1.4f, 32f, true);
            CineKit.SpotAt(s, new Vector3(-1.8f, 2.8f, -2.4f), heroHeadL + Vector3.down * 0.5f, new Color(0.5f, 0.55f, 0.75f), 0.5f, 45f);
            // Front keys from the other one's side (the bill is behind the Collector, so his face and your visor need them).
            var dL = d;
            CineKit.SpotAt(s, heroHeadL + dL * 1.6f - Vector3.Cross(Vector3.up, dL) * 0.9f + Vector3.up * 0.9f, heroHeadL, new Color(0.95f, 0.9f, 1f), 1.6f, 26f);
            CineKit.SpotAt(s, colHeadL - dL * 1.6f + Vector3.Cross(Vector3.up, dL) * 0.9f + Vector3.up * 0.7f, colHeadL, new Color(1f, 0.85f, 0.85f), 1.2f, 26f);

            Shot(9f, P(0f, 1.6f, -4.4f), P(0f, 2.2f, 4.2f), P(0f, 1.75f, -2.4f), P(0f, 2.25f, 4.2f), 42f, 38f);
            Also(FadeBlack(0f, 1.3f));
            yield return Wait(1.2f);
            yield return Narrate("You woke up as something else. Something HSC owns. And then the bill came.",
                "You woke up as something else. Something H.S.C. owns. And then the bill came.");
            Vector3 overHero = heroHead - d * 1.15f + right * 0.75f + Vector3.up * 0.12f;
            Vector3 overCol = colHead + d * 1.15f - right * 0.75f + Vector3.up * 0.04f;
            Shot(7f, overHero, colHead, overHero + d * 0.2f, colHead, 34f, 30f);
            yield return Say(VoiceCast.Collector, "The Collector", CCollector, "Since you can't pay off your tab, you will work for me until your debt is paid.");
            Shot(5f, overCol, heroHead, overCol - d * 0.15f, heroHead, 34f, 31f);
            yield return Say(HeroVoice, "You", HeroColor, "But what if I don't want to work with you?");
            Shot(5f, colHead - d * 1.3f + right * 0.15f, colHead, colHead - d * 1.0f + right * 0.1f, colHead, 26f, 22f);
            yield return Say(VoiceCast.Collector, "The Collector", CCollector, "Then we'll shut you down permanently.");
            Shot(5f, overCol, heroHead, overCol - d * 0.2f, heroHead, 31f, 28f);
            yield return Say(HeroVoice, "You", HeroColor, "Okay, you win. I'll work for you.");
            Shot(11f, P(-3.6f, 2.2f, -3.2f), P(0f, 2.2f, 4.2f), P(-2.3f, 1.9f, -2.5f), P(0f, 2.2f, 4.2f), 40f, 35f);
            yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "The corporation saved your life. In return, you are required to serve it.");
            yield return Narrate("Every week, HSC brings you in for maintenance. Every week, you forget a little more.",
                "Every week, H.S.C. brings you in for maintenance. Every week, you forget a little more.");
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== 8. The HSC tower

        IEnumerator Tower()
        {
            ClearSet();
            CityLook();
            Vector3 door, basePos, outward;
            float top;
            if (HscHeadquarters.Exists)
            {
                door = HscHeadquarters.Entrance;
                basePos = HscHeadquarters.Position;
                top = HscHeadquarters.Top;
                outward = HscHeadquarters.Outward;
            }
            else
            {
                var pl = CityPlayerSpawner.Player;
                basePos = pl != null ? pl.transform.position : Vector3.zero;
                door = basePos;
                top = basePos.y + 120f;
                outward = Vector3.back;
            }
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.back;
            var side = Vector3.Cross(Vector3.up, outward);
            float h = Mathf.Max(40f, top - door.y);
            float dist = Mathf.Clamp(CityZones.RoadWidth * 0.6f, 8f, 14f);
            ShotF(17f, t =>
            {
                float up = Mathf.Pow(t, 1.35f);
                var p = door + outward * (dist + up * 30f) + side * Mathf.Lerp(-7f, 7f, t) + Vector3.up * Mathf.Lerp(2.5f, h * 1.08f, up);
                var look = new Vector3(basePos.x, door.y, basePos.z) + Vector3.up * Mathf.Lerp(h * 0.55f, h * 0.92f, t);
                return (p, Look(p, look), Mathf.Lerp(64f, 50f, t));
            });
            Also(FadeBlack(0f, 1.6f));
            yield return Wait(1.2f);
            yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "HSC. Here for all your needs.", "H. S. C. Here for all your needs.");
            yield return Narrate("Now you hunt for them. One bounty at a time, you pay them back.");
            yield return Narrate("But every week you wake up next to a burnt little teddy bear... and you don't know why.");
            Also(TitleCard("HELIX CITY", "", 0f, 4.6f));
            yield return Wait(5f);
            yield return FadeBlack(1f, 1.5f);
            yield return Wait(0.8f);
        }

        // ================================================================== waking up in the apartment

        IEnumerator WakeUp()
        {
            ClearSet();
            CityLook();
            SetBlack(1f);
            var bed = RestBed.Apartment;
            var pc = _pc;
            if (bed == null || pc == null)
            {
                yield return FadeBlack(0f, 1f, true);
                yield break;
            }
            var bt = bed.transform;
            var fwd = bt.forward;     // towards the foot of the bed
            var right = bt.right;
            var top = bt.position;    // the mattress
            StoryDirector.PrepareApartment();
            var teddy = StoryDirector.TeddyPosition(bed);

            var lying = top - fwd * 0.95f + Vector3.up * 0.34f;          // head on the pillow
            var sitting = top - fwd * 0.88f + Vector3.up * 0.86f;
            // On your back, looking up and a little down the bed: the top of the view is the headboard.
            var lyingRot = Quaternion.LookRotation((Vector3.up + fwd * 0.35f).normalized, -fwd);
            ShotF(1f, t => (lying, lyingRot, 62f));
            _bootPanel.gameObject.SetActive(true);
            _boot.text = "";
            SetLids(1f);
            SetBlack(0f);
            yield return Wait(0.8f);
            Sfx(CineKit.Chime, 0.8f);
            Also(BootText());
            yield return Lids(1f, 0.55f, 0.7f);
            yield return Lids(0.55f, 1f, 0.25f);
            yield return Wait(0.35f);
            yield return Lids(1f, 0.2f, 1.1f);
            if (StoryState.PlaysDaughter)
                yield return Say(VoiceCast.System, "HSC Neural OS", CSystem, "Unregistered subject. Memory partition intact. Good morning.");
            else
                yield return Say(VoiceCast.System, "HSC Neural OS", CSystem, "Memory partition restored. Weekly maintenance complete. Good morning.");
            yield return Lids(0.2f, 0f, 0.6f);
            // Sit up, look down the room, then at the bear.
            var seatedLook = sitting + fwd * 2f + Vector3.down * 0.7f;
            ShotF(2.6f, t =>
            {
                var p = Vector3.Lerp(lying, sitting, t);
                var r = Quaternion.Slerp(lyingRot, Look(sitting, seatedLook), t);
                return (p, r, Mathf.Lerp(62f, 58f, t));
            });
            yield return Wait(2.6f);
            _bootPanel.gameObject.SetActive(false);
            var bearLook = teddy + Vector3.up * 0.1f;
            ShotF(2.2f, t => (sitting, Quaternion.Slerp(Look(sitting, seatedLook), Look(sitting, bearLook), t), Mathf.Lerp(58f, 50f, t)));
            yield return Wait(2.4f);
            if (StoryState.PlaysDaughter)
                yield return Say(HeroVoice, "You", HeroColor, "...Dad's tie. I'll bring you back. I promise.");
            else
                yield return Say(HeroVoice, "You", HeroColor, "...Where did you come from?");
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 0.5f);
            // On your feet, at the side of the bed, facing it.
            var stand = StoryDirector.StandPosition(bed);
            var face = teddy - stand;
            face.y = 0f;
            pc.Teleport(stand, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : fwd, Vector3.up));
            ShowPlayer(true);
            _shot = null;
            if (_cam != null) _cam.enabled = false;
            if (_playerCam != null) _playerCam.enabled = true;
            yield return Wait(0.2f);
            yield return FadeBlack(0f, 0.9f, true);
        }

        IEnumerator BootText()
        {
            string[] lines = StoryState.PlaysDaughter ? new[]
            {
                "HSC NEURAL OS 7.3 ................. BOOT",
                "OPTICAL IMPLANTS .................. <color=#7dffb0>ONLINE</color>",
                "MOTOR CONTROL ..................... <color=#7dffb0>ONLINE</color>",
                "MEMORY PARTITION .................. <color=#7dffb0>INTACT</color>",
                "EMOTIONAL SUPPRESSION ............. <color=#ff6677>OFFLINE</color>",
                "",
                "SUBJECT   HSC-MED-0002      COMPATIBILITY   <color=#7dffb0>PERFECT</color>",
                "HSC REGISTRY   <color=#ff6677>NOT FOUND</color>",
            } : new[]
            {
                "HSC NEURAL OS 7.3 ................. BOOT",
                "OPTICAL IMPLANTS .................. <color=#7dffb0>ONLINE</color>",
                "MOTOR CONTROL ..................... <color=#7dffb0>ONLINE</color>",
                "MEMORY PARTITION .................. <color=#7dffb0>RESTORED</color>",
                "WEEKLY MAINTENANCE ................ <color=#7dffb0>COMPLETE</color>",
                "",
                "SUBJECT   HSC-MED-0001      COMPATIBILITY   <color=#ffcc55>PARTIAL</color>",
                "OUTSTANDING BALANCE   <color=#ff6677>$100,000,000</color>",
            };
            var sb = new System.Text.StringBuilder();
            foreach (var l in lines)
            {
                sb.AppendLine(l);
                if (_boot != null) _boot.text = sb.ToString();
                for (float t = 0f; t < 0.32f; t += Time.unscaledDeltaTime) yield return null;
            }
        }

        // ================================================================== small helpers

        /// <summary>Moves its object at a constant speed (a conveyor, a walker, the road), optionally wrapping round.</summary>
        class Mover : MonoBehaviour
        {
            public Vector3 velocity;
            /// <summary>0 = x, 1 = y, 2 = z (local axis to wrap along).</summary>
            public int wrapAxis = 2;
            public float wrapMin, wrapSpan;

            void Update()
            {
                var p = transform.localPosition + (transform.parent != null ? transform.parent.InverseTransformVector(velocity) : velocity) * Time.unscaledDeltaTime;
                if (wrapSpan > 0f)
                {
                    float v = p[wrapAxis];
                    if (v < wrapMin) v += wrapSpan;
                    else if (v > wrapMin + wrapSpan) v -= wrapSpan;
                    p[wrapAxis] = v;
                }
                transform.localPosition = p;
            }
        }

        /// <summary>A screen that keeps glitching (HSC-MED-0002).</summary>
        class Glitch : MonoBehaviour
        {
            public Text text;
            float _next;

            void Update()
            {
                if (text == null) return;
                if (Time.unscaledTime < _next) return;
                bool off = UnityEngine.Random.value < 0.25f;
                var c = text.color;
                c.a = off ? 0.15f : 1f;
                text.color = c;
                transform.localPosition = new Vector3(off ? 0.006f : 0f, transform.localPosition.y, transform.localPosition.z);
                _next = Time.unscaledTime + (off ? 0.05f : UnityEngine.Random.Range(0.15f, 0.6f));
            }
        }

        // ================================================================== the script (baked by Tools ▸ Voices ▸ Bake Voice Lines)

        [VoiceScript]
        static IEnumerable<ScriptedLine> Script()
        {
            var n = VoiceCast.Narrator;
            const string w = "Intro cinematic";
            yield return new ScriptedLine(n, "November, 3026. America is choosing a president.", "November, thirty twenty-six. America is choosing a president.", w);
            yield return new ScriptedLine(n, "One candidate speaks for the people no one else will. Synths. Cyborgs.", null, w);
            yield return new ScriptedLine(VoiceCast.Stalbert, "Regardless of whether we were born, built, augmented, or assembled, we deserve the right to determine who we are and how we exist.", null, w);
            yield return new ScriptedLine(n, "Malik \"AI\" Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.",
                "Malik, A.I., Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.", w);
            yield return new ScriptedLine(VoiceCast.HscAnnouncer, "HSC. Human Systems Check. Here for all your needs.", "H. S. C. Human Systems Check. Here for all your needs.", w);
            yield return new ScriptedLine(n, "Under Stalbert, Human Systems Check builds Synths by the million. They work. They serve. They are everywhere.", null, w);
            yield return new ScriptedLine(VoiceCast.HscAnnouncer, "Here for all your needs.", null, w);
            yield return new ScriptedLine(n, "Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.", null, w);
            yield return new ScriptedLine(n, "Synths were hunted for acting too human. Cyborgs became relics of a war no one wanted to remember. Some were shut down. The rest still wander, looking for a purpose.", null, w);
            yield return new ScriptedLine(n, "Helix City. The Slums. Packed, neglected, dangerous. Poverty, crime, and whatever gets you through the night.", null, w);
            yield return new ScriptedLine(n, "You were born here. You raised your daughter here.", null, w);
            yield return new ScriptedLine(n, "One night, on the way home...", null, w);
            yield return new ScriptedLine(n, "No medical card. No insurance. No ambulance was ever coming.", null, w);
            yield return new ScriptedLine(n, "By the time anyone got you to a hospital, there wasn't much of you left.", null, w);
            yield return new ScriptedLine(VoiceCast.DrKalisky, "Front half burned. Skull fractured. Retinas seared. They'll have to come out.", null, w);
            yield return new ScriptedLine(VoiceCast.Nurse, "No identification, doctor. Everything burned in the crash.", null, w);
            yield return new ScriptedLine(VoiceCast.DrKalisky, "The brain is intact. That's all we need. Prepare for emergency cybernetic reconstruction.", null, w);
            yield return new ScriptedLine(VoiceCast.Nurse, "Compatibility is only partial.", null, w);
            yield return new ScriptedLine(VoiceCast.DrKalisky, "Partial will have to do. Begin.", null, w);
            yield return new ScriptedLine(n, "You woke up as something else. Something HSC owns. And then the bill came.", "You woke up as something else. Something H.S.C. owns. And then the bill came.", w);
            yield return new ScriptedLine(VoiceCast.Collector, "Since you can't pay off your tab, you will work for me until your debt is paid.", null, w);
            yield return new ScriptedLine(VoiceCast.Player, "But what if I don't want to work with you?", null, w);
            yield return new ScriptedLine(VoiceCast.Collector, "Then we'll shut you down permanently.", null, w);
            yield return new ScriptedLine(VoiceCast.Player, "Okay, you win. I'll work for you.", null, w);
            yield return new ScriptedLine(VoiceCast.DrKalisky, "The corporation saved your life. In return, you are required to serve it.", null, w);
            yield return new ScriptedLine(n, "Every week, HSC brings you in for maintenance. Every week, you forget a little more.", "Every week, H.S.C. brings you in for maintenance. Every week, you forget a little more.", w);
            yield return new ScriptedLine(VoiceCast.HscAnnouncer, "HSC. Here for all your needs.", "H. S. C. Here for all your needs.", w);
            yield return new ScriptedLine(n, "Now you hunt for them. One bounty at a time, you pay them back.", null, w);
            yield return new ScriptedLine(n, "But every week you wake up next to a burnt little teddy bear... and you don't know why.", null, w);
            const string wk = "Wake-up";
            yield return new ScriptedLine(VoiceCast.System, "Memory partition restored. Weekly maintenance complete. Good morning.", null, wk);
            yield return new ScriptedLine(VoiceCast.Player, "...Where did you come from?", null, wk);
            yield return new ScriptedLine(VoiceCast.System, "Unregistered subject. Memory partition intact. Good morning.", null, wk);
            yield return new ScriptedLine(VoiceCast.Daughter, "...Dad's tie. I'll bring you back. I promise.", null, wk);
        }
    }
}
