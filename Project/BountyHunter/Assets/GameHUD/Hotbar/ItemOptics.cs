using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>An optic's mesh and where its sight line is (in mount space: origin on top of the rail, +Z forward).</summary>
    public sealed class OpticModel
    {
        public Mesh mesh;
        public int[] slots;
        /// <summary>A point on the sight line (the reticle).</summary>
        public Vector3 eyePoint;
        /// <summary>Distance from the eye to <see cref="eyePoint"/> when aiming.</summary>
        public float relief;
    }

    /// <summary>
    /// Optics built in code that mount on a gun's top rail (<see cref="WeaponDefinition.sight"/>): an open reflex
    /// red dot, a boxy holographic sight with a ring-and-dot reticle, and a 4x tube scope on rings. Lenses are
    /// see-through; reticles glow in the weapon's reticle colour.
    /// </summary>
    public static class ItemOptics
    {
        static readonly Dictionary<SightType, OpticModel> Cache = new Dictionary<SightType, OpticModel>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        const int Polymer = (int)ItemSlot.Polymer, Metal = (int)ItemSlot.Metal, Steel = (int)ItemSlot.Steel, Rubber = (int)ItemSlot.Rubber,
                  Glow = (int)ItemSlot.Glow, Lens = (int)ItemSlot.Lens, Clear = (int)ItemSlot.LensClear, Reticle = (int)ItemSlot.Reticle;

        public static OpticModel Get(SightType sight)
        {
            if (Cache.TryGetValue(sight, out var o) && o != null && o.mesh != null) return o;
            o = new OpticModel();
            var b = new ItemMeshBuilder();
            switch (sight)
            {
                case SightType.Holographic: Holo(o, b); break;
                case SightType.Scope: Scope(o, b); break;
                default: RedDot(o, b); break;
            }
            o.mesh = b.ToMesh("Optic_" + sight, out o.slots);
            Cache[sight] = o;
            return o;
        }

        static Vector2 P(float along, float r) => new Vector2(along, r);

        /// <summary>Small open reflex sight: clamp, low body, a hooded window and a single dot.</summary>
        static void RedDot(OpticModel o, ItemMeshBuilder b)
        {
            const float h = 0.03f, wx = 0.0118f, wy = 0.0098f, zw = 0.012f;
            b.Box(Metal, new Vector3(0f, 0.004f, 0f), new Vector3(0.026f, 0.008f, 0.044f), 0.0015f);
            b.Box(Metal, new Vector3(0.0135f, 0.003f, 0.002f), new Vector3(0.004f, 0.008f, 0.026f), 0.001f);          // clamp lever
            b.Box(Polymer, new Vector3(0f, 0.0135f, -0.004f), new Vector3(0.029f, 0.012f, 0.034f), 0.003f);           // body
            // Hood round the window.
            b.Box(Polymer, new Vector3(0f, h + wy + 0.0016f, zw), new Vector3(2f * wx + 0.0064f, 0.0032f, 0.012f), 0.001f);
            for (int side = -1; side <= 1; side += 2)
                b.Box(Polymer, new Vector3(side * (wx + 0.0016f), h + 0.0016f - 0.002f, zw), new Vector3(0.0032f, 2f * wy + 0.0072f, 0.012f), 0.001f);
            b.Box(Clear, new Vector3(0f, h, zw + 0.004f), new Vector3(2f * wx, 2f * wy, 0.0008f));
            // The dot, with a faint ring of glow round it so it reads against bright neon.
            b.Cyl(Reticle, new Vector3(0f, h, zw + 0.0030f), new Vector3(0f, h, zw + 0.0034f), 0.00078f, 12);
            b.Torus(Reticle, new Vector3(0f, h, zw + 0.0032f), Vector3.forward, 0.0016f, 0.00018f, 20, 3);
            // Brightness knob, battery cap, glowing trim.
            b.Cyl(Metal, new Vector3(0.0145f, 0.016f, -0.012f), new Vector3(0.0185f, 0.016f, -0.012f), 0.0042f, 14, false, true, 0.0008f);
            b.Cyl(Metal, new Vector3(0f, 0.0195f, -0.014f), new Vector3(0f, 0.0225f, -0.014f), 0.004f, 14, false, true, 0.0008f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0146f, 0.012f, -0.004f), new Vector3(0.0006f, 0.0018f, 0.022f));
            o.eyePoint = new Vector3(0f, h, zw + 0.0032f);
            o.relief = 0.2f;
        }

        /// <summary>Boxy holographic sight: tunnel hood with front and rear windows, ring-and-dot reticle.</summary>
        static void Holo(OpticModel o, ItemMeshBuilder b)
        {
            const float h = 0.034f, zf = 0.031f, zr = -0.016f;
            b.Box(Metal, new Vector3(0f, 0.004f, 0.006f), new Vector3(0.03f, 0.008f, 0.07f), 0.002f);
            b.Box(Metal, new Vector3(0.0158f, 0.0035f, 0.006f), new Vector3(0.004f, 0.007f, 0.03f), 0.001f);          // cross-bolt nut
            b.Box(Polymer, new Vector3(0f, 0.0145f, 0.022f), new Vector3(0.033f, 0.014f, 0.046f), 0.003f);            // battery housing
            // Tunnel hood.
            float hoodLen = zf - zr + 0.004f, hoodZ = (zf + zr) * 0.5f;
            b.Box(Polymer, new Vector3(0f, h + 0.0148f, hoodZ), new Vector3(0.035f, 0.0035f, hoodLen), 0.0012f);
            for (int side = -1; side <= 1; side += 2)
                b.Box(Polymer, new Vector3(side * 0.0158f, h - 0.001f, hoodZ), new Vector3(0.0034f, 0.033f, hoodLen), 0.0012f);
            b.Box(Polymer, new Vector3(0f, 0.0205f, zr + 0.006f), new Vector3(0.028f, 0.003f, 0.014f), 0.001f);         // window sill
            b.Box(Clear, new Vector3(0f, h, zf), new Vector3(0.0285f, 0.027f, 0.0008f));
            b.Box(Clear, new Vector3(0f, h, zr), new Vector3(0.0285f, 0.027f, 0.0008f));
            // Reticle: a 65 MOA-style ring round a centre dot, projected near the front window.
            float zret = zf - 0.003f;
            b.Torus(Reticle, new Vector3(0f, h, zret), Vector3.forward, 0.0046f, 0.00042f, 36, 4);
            b.Box(Reticle, new Vector3(0f, h, zret), new Vector3(0.0009f, 0.0009f, 0.0004f));
            for (int k = 0; k < 4; k++)
            {
                var dir = Quaternion.Euler(0f, 0f, k * 90f) * Vector3.up;
                b.Box(Reticle, new Vector3(0f, h, zret) + dir * 0.0046f, new Vector3(0.0007f, 0.0007f, 0.0004f) + new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), 0f) * 0.0012f);
            }
            // Buttons on the back, side knob, glow strip.
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.007f, 0.0145f, -0.0012f), new Vector3(0.006f, 0.004f, 0.0016f), 0.0006f);
            b.Cyl(Polymer, new Vector3(0.0165f, 0.0145f, 0.03f), new Vector3(0.0215f, 0.0145f, 0.03f), 0.0048f, 14, false, true, 0.001f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0176f, h + 0.008f, hoodZ), new Vector3(0.0006f, 0.0016f, hoodLen * 0.7f));
            o.eyePoint = new Vector3(0f, h, zret);
            o.relief = 0.2f;
        }

        /// <summary>4x tube scope on two rings: turrets, objective and ocular bells, glowing rings.</summary>
        static void Scope(OpticModel o, ItemMeshBuilder b)
        {
            const float c = 0.042f, tubeR = 0.0127f;
            // Rings.
            for (int k = -1; k <= 1; k += 2)
            {
                float z = k * 0.045f;
                b.Box(Metal, new Vector3(0f, 0.005f, z), new Vector3(0.026f, 0.01f, 0.02f), 0.0015f);
                b.Box(Metal, new Vector3(0f, 0.018f, z), new Vector3(0.014f, 0.02f, 0.014f), 0.0015f);
                b.Cyl(Metal, new Vector3(0f, c, z - 0.008f), new Vector3(0f, c, z + 0.008f), tubeR + 0.003f, 24, true, true, 0.0012f);
                b.Box(Steel, new Vector3(0.0165f, c - 0.004f, z), new Vector3(0.004f, 0.006f, 0.01f), 0.0008f);
            }
            // Main tube, saddle, turrets.
            b.Cyl(Metal, new Vector3(0f, c, -0.078f), new Vector3(0f, c, 0.09f), tubeR, 24, false, false);
            b.Box(Metal, new Vector3(0f, c, 0.0f), new Vector3(0.03f, 0.03f, 0.036f), 0.005f);
            b.Cyl(Metal, new Vector3(0f, c + 0.014f, 0f), new Vector3(0f, c + 0.026f, 0f), 0.0105f, 20, false, false);
            b.Cyl(Polymer, new Vector3(0f, c + 0.026f, 0f), new Vector3(0f, c + 0.034f, 0f), 0.0118f, 20, false, true, 0.0012f);
            b.Torus(Glow, new Vector3(0f, c + 0.0262f, 0f), Vector3.up, 0.0119f, 0.0006f, 24, 4);
            b.Cyl(Metal, new Vector3(0.014f, c, 0f), new Vector3(0.026f, c, 0f), 0.0105f, 20, false, false);
            b.Cyl(Polymer, new Vector3(0.026f, c, 0f), new Vector3(0.033f, c, 0f), 0.0115f, 20, false, true, 0.0012f);
            b.Cyl(Polymer, new Vector3(-0.014f, c, 0.004f), new Vector3(-0.024f, c, 0.004f), 0.0075f, 16, false, true, 0.001f);   // illumination dial
            // Objective bell + lens (front).
            b.Lathe(Metal, new Vector3(0f, c, 0.09f), new Vector3(0f, c, 0.2f), new[] { P(0f, tubeR), P(0.026f, 0.0212f), P(0.066f, 0.0212f), P(0.07f, 0.0198f) }, 28, false, false);
            b.Cyl(Lens, new Vector3(0f, c, 0.155f), new Vector3(0f, c, 0.157f), 0.0198f, 28, true, true);
            b.Torus(Glow, new Vector3(0f, c, 0.1598f), Vector3.forward, 0.0205f, 0.0007f, 28, 4);
            // Ocular bell + eyepiece (back).
            b.Lathe(Polymer, new Vector3(0f, c, -0.078f), new Vector3(0f, c, -0.2f), new[] { P(0f, tubeR), P(0.016f, 0.0182f), P(0.052f, 0.0182f) }, 28, false, false);
            b.Cyl(Rubber, new Vector3(0f, c, -0.13f), new Vector3(0f, c, -0.142f), 0.0188f, 28, false, false);
            b.Cyl(Lens, new Vector3(0f, c, -0.137f), new Vector3(0f, c, -0.135f), 0.016f, 28, true, true);
            b.Torus(Glow, new Vector3(0f, c, -0.09f), Vector3.forward, 0.0168f, 0.0007f, 28, 4);
            o.eyePoint = new Vector3(0f, c, -0.142f);
            o.relief = 0.09f;
        }
    }
}
