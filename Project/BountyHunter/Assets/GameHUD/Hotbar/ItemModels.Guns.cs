using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// The gun-shop weapons built in code: a .50 hand cannon, a machine pistol with an extended magazine, an
    /// assault rifle, a battle rifle, a drum-fed auto shotgun, a belt-box light machine gun, a coil railgun, a
    /// plasma rifle and a combat knife. Real-world sizes, +Z = barrel, grips placed for the first-person arms and
    /// other players' characters.
    /// </summary>
    public static partial class ItemModels
    {
        static bool BuildGun(ItemIconShape shape, ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            switch (shape)
            {
                case ItemIconShape.HandCannon: HandCannon(m, b, s, g); return true;
                case ItemIconShape.MachinePistol: MachinePistol(m, b, s, g, ir); return true;
                case ItemIconShape.AssaultRifle: AssaultRifle(m, b, s, g, ir); return true;
                case ItemIconShape.BattleRifle: BattleRifle(m, b, s, g, ir); return true;
                case ItemIconShape.AutoShotgun: AutoShotgun(m, b, s, g, ir); return true;
                case ItemIconShape.LMG: Lmg(m, b, s, g, ir); return true;
                case ItemIconShape.Railgun: Railgun(m, b, s, g, ir); return true;
                case ItemIconShape.PlasmaRifle: PlasmaRifle(m, b, s, g, ir); return true;
                case ItemIconShape.Knife: Knife(m, b); return true;
                default: return false;
            }
        }

        /// <summary>The support hand of a two-handed pistol grip (wrapped round the firing hand).</summary>
        static HandGrip PistolSupport(float dz = 0f, float dy = 0f) =>
            HandGrip.Rod(new Vector3(-0.022f, -0.05f + dy, -0.017f + dz), new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f), 0.86f, -1f, 0.55f);

        /// <summary>A row of rail teeth from <paramref name="z0"/> to <paramref name="z1"/> with the top at <paramref name="top"/>.</summary>
        static void RailTeeth(ItemMeshBuilder b, float top, float z0, float z1, float width = 0.022f)
        {
            b.Box(Metal, new Vector3(0f, top - 0.0055f, (z0 + z1) * 0.5f), new Vector3(width, 0.005f, z1 - z0), 0.001f);
            int n = Mathf.FloorToInt((z1 - z0) / 0.02f);
            for (int k = 0; k < n; k++) b.Box(Metal, new Vector3(0f, top - 0.002f, z0 + 0.01f + k * 0.02f), new Vector3(width, 0.004f, 0.007f), 0.0008f);
        }

        // ------------------------------------------------------------------ hand cannon

        /// <summary>Heavy .50 semi-auto: tall slide with a vented rib, two-port compensator, beavertail and hammer.</summary>
        static void HandCannon(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g)
        {
            m.style = HoldStyle.Pistol;
            const float top = 0.08f, bore = 0.057f;
            // Slide (moves back when firing).
            s.Extrude(Metal, new[] { P(-0.05f, 0.037f), P(0.19f, 0.037f), P(0.194f, 0.05f), P(0.19f, top - 0.006f), P(0.182f, top), P(-0.044f, top), P(-0.05f, top - 0.008f) }, -0.0165f, 0.0165f, 0.003f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 7; k++) s.Box(Polymer, new Vector3(side * 0.0168f, 0.058f, -0.043f + k * 0.0055f), new Vector3(0.0008f, 0.026f, 0.0022f));
                s.Box(Bore, new Vector3(side * 0.0167f, 0.065f, 0.11f), new Vector3(0.0008f, 0.008f, 0.07f));
                s.Box(Glow, new Vector3(side * 0.0168f, 0.0475f, 0.09f), new Vector3(0.0008f, 0.0025f, 0.14f));
            }
            // Vented top rib, rear notch sight, glowing front post.
            s.Box(Metal, new Vector3(0f, top + 0.003f, 0.08f), new Vector3(0.012f, 0.006f, 0.2f), 0.001f);
            for (int k = 0; k < 8; k++) s.Box(Bore, new Vector3(0f, top + 0.0061f, 0.005f + k * 0.022f), new Vector3(0.0124f, 0.0012f, 0.008f));
            s.Box(Polymer, new Vector3(0f, top + 0.004f, -0.038f), new Vector3(0.024f, 0.008f, 0.009f), 0.001f);
            for (int side = -1; side <= 1; side += 2) s.Box(Polymer, new Vector3(side * 0.0075f, top + 0.011f, -0.038f), new Vector3(0.008f, 0.008f, 0.009f), 0.001f);
            s.Box(Polymer, new Vector3(0f, top + 0.0095f, 0.176f), new Vector3(0.004f, 0.011f, 0.007f), 0.0008f);
            s.Box(Glow, new Vector3(0f, top + 0.0128f, 0.1724f), new Vector3(0.0026f, 0.0026f, 0.0012f));
            m.slideTravel = new Vector3(0f, 0f, -0.04f);

            // Compensator and barrel crown.
            b.Extrude(Metal, new[] { P(0.194f, 0.04f), P(0.24f, 0.04f), P(0.244f, 0.05f), P(0.24f, 0.074f), P(0.194f, 0.074f) }, -0.0155f, 0.0155f, 0.003f);
            for (int k = 0; k < 2; k++)
            {
                b.Box(Bore, new Vector3(0f, 0.0742f, 0.206f + k * 0.018f), new Vector3(0.012f, 0.0012f, 0.01f));
                for (int side = -1; side <= 1; side += 2) b.Box(Bore, new Vector3(side * 0.0156f, 0.062f, 0.206f + k * 0.018f), new Vector3(0.001f, 0.012f, 0.008f));
            }
            b.Tube(Steel, Bore, new Vector3(0f, bore, 0.236f), new Vector3(0f, bore, 0.2445f), 0.0085f, 0.0062f, 16, 0.02f);

            // Frame, accessory rail, beavertail, hammer.
            b.Extrude(Polymer, new[] { P(-0.046f, 0.012f), P(0.185f, 0.012f), P(0.19f, 0.02f), P(0.185f, 0.0375f), P(-0.046f, 0.0375f) }, -0.0145f, 0.0145f, 0.002f);
            for (int k = 0; k < 4; k++) b.Box(Metal, new Vector3(0f, 0.0105f, 0.13f + k * 0.014f), new Vector3(0.02f, 0.003f, 0.006f), 0.0005f);
            Grip(b, 0f, 0f);
            TriggerGuard(b, 0f, 0f);
            b.Box(Polymer, new Vector3(0f, 0.03f, -0.054f), new Vector3(0.026f, 0.01f, 0.016f), 0.003f);
            b.Box(Steel, new Vector3(0f, 0.068f, -0.056f), new Vector3(0.008f, 0.016f, 0.01f), 0.0015f, Quaternion.Euler(-20f, 0f, 0f));
            b.Box(Metal, new Vector3(-0.0153f, 0.03f, 0.012f), new Vector3(0.0016f, 0.004f, 0.026f), 0.0005f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0146f, 0.024f, 0.12f), new Vector3(0.0008f, 0.0022f, 0.08f));

            // Magazine (only the base plate shows until it's pulled).
            g.Extrude(Metal, new[] { P(-0.0745f, -0.1015f), P(-0.027f, -0.1045f), P(-0.0258f, -0.115f), P(-0.076f, -0.112f) }, -0.015f, 0.015f, 0.0015f);
            g.Extrude(Metal, new[] { P(-0.069f, -0.102f), P(-0.031f, -0.104f), P(-0.008f, -0.002f), P(-0.044f, 0.004f) }, -0.011f, 0.011f, 0.001f);
            m.magEject = new Vector3(0f, -0.974f, -0.227f);
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.125f, -0.05f), new Vector3(0f, 0.15f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);

            m.muzzle = new Vector3(0f, bore, 0.246f);
            m.stock = new Vector3(0f, -0.01f, -0.06f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, top + 0.015f, -0.038f);
            m.ironRelief = 0.28f;
            m.hasRail = true;
            m.opticOnSlide = true;
            m.opticMount = new Vector3(0f, top + 0.006f, 0.03f);
            m.right = RightOnGrip(0f, 0f);
            m.left = PistolSupport();
        }

        // ------------------------------------------------------------------ machine pistol

        /// <summary>Compact automatic: closed-bolt upper with a vented shroud, flash hider, top rail, 30-round magazine.</summary>
        static void MachinePistol(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Pistol;
            const float bore = 0.052f, railTop = 0.0805f;
            b.Extrude(Metal, new[] { P(-0.05f, 0.036f), P(0.135f, 0.036f), P(0.14f, 0.046f), P(0.135f, 0.072f), P(-0.045f, 0.073f), P(-0.05f, 0.066f) }, -0.0155f, 0.0155f, 0.0025f);
            RailTeeth(b, railTop, -0.04f, 0.125f, 0.018f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    b.Box(Bore, new Vector3(side * 0.0156f, 0.055f, 0.075f + k * 0.02f), new Vector3(0.0012f, 0.012f, 0.012f));
                    b.Box(Glow, new Vector3(side * 0.0158f, 0.055f, 0.075f + k * 0.02f), new Vector3(0.0006f, 0.008f, 0.003f));
                }
                b.Box(Glow, new Vector3(side * 0.0157f, 0.043f, 0.0f), new Vector3(0.0008f, 0.0025f, 0.08f));
            }
            b.Box(Bore, new Vector3(0.0157f, 0.055f, 0.01f), new Vector3(0.001f, 0.013f, 0.04f));   // ejection port
            b.Cyl(Steel, new Vector3(0f, bore, 0.135f), new Vector3(0f, bore, 0.17f), 0.0075f, 16, false, false);
            b.Tube(Metal, Bore, new Vector3(0f, bore, 0.165f), new Vector3(0f, bore, 0.193f), 0.0105f, 0.0058f, 16, 0.02f);
            for (int k = 0; k < 3; k++)
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Bore, new Vector3(side * 0.0102f, bore, 0.172f + k * 0.007f), new Vector3(0.0016f, 0.007f, 0.0035f));
            // Frame, grip, guard, sling plate.
            b.Extrude(Polymer, new[] { P(-0.048f, 0.012f), P(0.13f, 0.012f), P(0.134f, 0.02f), P(0.13f, 0.0365f), P(-0.048f, 0.0365f) }, -0.0135f, 0.0135f, 0.002f);
            Grip(b, 0f, 0f);
            TriggerGuard(b, 0f, 0f);
            b.Box(Metal, new Vector3(0f, 0.052f, -0.054f), new Vector3(0.022f, 0.026f, 0.008f), 0.002f);
            b.Box(Metal, new Vector3(-0.0143f, 0.026f, -0.02f), new Vector3(0.002f, 0.006f, 0.012f), 0.0006f);   // selector

            // Charging knob and bolt face (kick back with every shot).
            s.Box(Polymer, new Vector3(0f, 0.076f, -0.044f), new Vector3(0.026f, 0.007f, 0.01f), 0.0015f);
            s.Box(Steel, new Vector3(0.0145f, 0.055f, 0.01f), new Vector3(0.003f, 0.01f, 0.036f), 0.0008f);
            m.slideTravel = new Vector3(0f, 0f, -0.028f);

            // Extended 30-round magazine: runs up inside the grip and well out of the bottom.
            g.Extrude(Metal, new[] { P(-0.069f, -0.1f), P(-0.031f, -0.102f), P(-0.008f, -0.002f), P(-0.044f, 0.004f) }, -0.0105f, 0.0105f, 0.001f);
            g.Extrude(Metal, new[] { P(-0.0705f, -0.098f), P(-0.0305f, -0.1f), P(-0.044f, -0.172f), P(-0.083f, -0.169f) }, -0.0115f, 0.0115f, 0.0015f);
            g.Extrude(Polymer, new[] { P(-0.0845f, -0.167f), P(-0.0425f, -0.17f), P(-0.0435f, -0.181f), P(-0.0855f, -0.178f) }, -0.0128f, 0.0128f, 0.0015f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0117f, -0.135f, -0.058f), new Vector3(0.0008f, 0.045f, 0.005f), 0f, Quaternion.Euler(-12f, 0f, 0f));
            m.magEject = new Vector3(0f, -0.974f, -0.227f);
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.19f, -0.064f), new Vector3(0f, 0.2f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);

            float line = railTop + 0.016f;
            IronSights(ir, railTop, line, -0.032f, 0.112f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, -0.032f);
            m.ironRelief = 0.27f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, 0.03f);
            m.muzzle = new Vector3(0f, bore, 0.194f);
            m.stock = new Vector3(0f, -0.01f, -0.06f);
            m.right = RightOnGrip(0f, 0f);
            m.left = PistolSupport();
        }

        // ------------------------------------------------------------------ assault rifle

        /// <summary>Angular rifle: metal upper, a long polymer handguard shell with glowing cut-outs, curved 30, adjustable stock.</summary>
        static void AssaultRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.0925f, bore = 0.046f, hgEnd = 0.405f;
            b.Extrude(Metal, new[] { P(-0.14f, 0.024f), P(0.14f, 0.024f), P(0.14f, 0.082f), P(-0.13f, 0.082f), P(-0.14f, 0.074f) }, -0.021f, 0.021f, 0.003f);
            b.Box(Bore, new Vector3(0.0212f, 0.052f, 0.02f), new Vector3(0.0012f, 0.018f, 0.06f));
            b.Box(Metal, new Vector3(0.022f, 0.052f, -0.035f), new Vector3(0.003f, 0.012f, 0.03f), 0.001f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0212f, 0.072f, 0.0f), new Vector3(0.0008f, 0.0025f, 0.24f));
            // Handguard shell with four cut-outs a side, glowing at their front edge.
            b.Extrude(Panel, new[] { P(0.13f, 0f), P(hgEnd - 0.025f, 0f), P(hgEnd, 0.02f), P(hgEnd, 0.07f), P(hgEnd - 0.02f, 0.083f), P(0.13f, 0.083f) }, -0.025f, 0.025f, 0.007f);
            for (int k = 0; k < 4; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(Bore, new Vector3(side * 0.0252f, 0.042f, 0.17f + k * 0.055f), new Vector3(0.0012f, 0.026f, 0.036f));
                    b.Box(Glow, new Vector3(side * 0.0254f, 0.042f, 0.17f + k * 0.055f + 0.0185f), new Vector3(0.0006f, 0.02f, 0.0015f));
                }
            // Lower receiver and magazine well.
            b.Extrude(Polymer, new[] { P(-0.125f, -0.004f), P(-0.035f, -0.012f), P(0.03f, -0.012f), P(0.03f, -0.05f), P(0.095f, -0.05f),
                                       P(0.1f, -0.012f), P(0.11f, 0f), P(0.11f, 0.025f), P(-0.13f, 0.025f) }, -0.0195f, 0.0195f, 0.003f);
            b.Box(Metal, new Vector3(-0.02f, 0.012f, -0.055f), new Vector3(0.002f, 0.008f, 0.016f), 0.0008f);
            Grip(b, -0.045f, -0.022f);
            TriggerGuard(b, -0.045f, -0.023f);
            RailTeeth(b, railTop, -0.14f, hgEnd - 0.01f);
            // Barrel and a three-port brake.
            b.Cyl(Steel, new Vector3(0f, bore, hgEnd), new Vector3(0f, bore, 0.47f), 0.0095f, 18, false, false);
            b.Box(Metal, new Vector3(0f, bore, 0.48f), new Vector3(0.03f, 0.026f, 0.04f), 0.004f);
            for (int k = 0; k < 3; k++)
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Bore, new Vector3(side * 0.0152f, bore, 0.468f + k * 0.012f), new Vector3(0.0012f, 0.016f, 0.006f));
            b.Tube(Metal, Bore, new Vector3(0f, bore, 0.497f), new Vector3(0f, bore, 0.501f), 0.011f, 0.006f, 16, 0.02f);
            // Buffer tube, stock with a cheek riser, butt pad.
            b.Cyl(Metal, new Vector3(0f, 0.05f, -0.13f), new Vector3(0f, 0.05f, -0.25f), 0.0145f, 16, false, true, 0.002f);
            b.Extrude(Polymer, new[] { P(-0.2f, 0.078f), P(-0.2f, 0.03f), P(-0.32f, -0.04f), P(-0.358f, -0.05f), P(-0.36f, 0.082f), P(-0.22f, 0.084f) }, -0.019f, 0.019f, 0.004f);
            b.Box(Panel, new Vector3(0f, 0.091f, -0.29f), new Vector3(0.032f, 0.016f, 0.11f), 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.016f, -0.366f), new Vector3(0.038f, 0.134f, 0.014f), 0.004f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0192f, 0.045f, -0.29f), new Vector3(0.0008f, 0.003f, 0.1f));

            s.Box(Steel, new Vector3(0.019f, 0.052f, 0.02f), new Vector3(0.0035f, 0.014f, 0.054f), 0.001f);
            s.Box(Polymer, new Vector3(0f, 0.079f, -0.142f), new Vector3(0.034f, 0.007f, 0.012f), 0.0015f);
            m.slideTravel = new Vector3(0f, 0f, -0.03f);

            g.Extrude(Metal, new[] { P(0.035f, -0.008f), P(0.09f, -0.008f), P(0.112f, -0.19f), P(0.062f, -0.197f) }, -0.012f, 0.012f, 0.0018f);
            g.Extrude(Polymer, new[] { P(0.058f, -0.194f), P(0.117f, -0.187f), P(0.119f, -0.199f), P(0.057f, -0.207f) }, -0.0135f, 0.0135f, 0.002f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0122f, -0.1f, 0.078f), new Vector3(0.0008f, 0.06f, 0.006f));
            m.magEject = new Vector3(0f, -1f, 0.1f).normalized;
            m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.14f, 0.085f), new Vector3(0f, 1f, 0.11f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);

            float line = railTop + 0.021f, rearZ = -0.11f, frontZ = hgEnd - 0.03f;
            IronSights(ir, railTop, line, rearZ, frontZ);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, rearZ);
            m.ironRelief = 0.12f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, 0.0f);
            m.muzzle = new Vector3(0f, bore, 0.503f);
            m.stock = new Vector3(0f, 0.016f, -0.373f);
            m.right = RightOnGrip(-0.045f, -0.022f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.012f, 0.3f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
        }

        // ------------------------------------------------------------------ battle rifle

        /// <summary>Heavy-calibre rifle: long vented handguard, folded bipod, big octagonal brake, 20-round box, skeleton stock.</summary>
        static void BattleRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.094f, bore = 0.048f, hgEnd = 0.46f, barrelEnd = 0.56f;
            b.Extrude(Metal, new[] { P(-0.15f, 0.026f), P(0.16f, 0.026f), P(0.16f, 0.084f), P(-0.14f, 0.084f), P(-0.15f, 0.076f) }, -0.022f, 0.022f, 0.003f);
            b.Box(Bore, new Vector3(0.0222f, 0.054f, 0.03f), new Vector3(0.0012f, 0.02f, 0.07f));
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0222f, 0.074f, 0.0f), new Vector3(0.0008f, 0.0025f, 0.26f));
            b.Extrude(Polymer, new[] { P(-0.13f, -0.004f), P(-0.035f, -0.014f), P(0.02f, -0.014f), P(0.02f, -0.05f), P(0.1f, -0.05f),
                                       P(0.104f, -0.014f), P(0.115f, 0f), P(0.115f, 0.027f), P(-0.136f, 0.027f) }, -0.0205f, 0.0205f, 0.003f);
            Grip(b, -0.05f, -0.024f);
            TriggerGuard(b, -0.05f, -0.025f);
            // Handguard with long vents.
            b.Extrude(Panel, new[] { P(0.16f, 0.006f), P(hgEnd, 0.006f), P(hgEnd + 0.01f, 0.018f), P(hgEnd + 0.01f, 0.074f), P(hgEnd, 0.084f), P(0.16f, 0.084f) }, -0.024f, 0.024f, 0.006f);
            for (int k = 0; k < 5; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(Bore, new Vector3(side * 0.0242f, 0.045f, 0.2f + k * 0.052f), new Vector3(0.0012f, 0.012f, 0.04f));
                    b.Box(Glow, new Vector3(side * 0.0244f, 0.045f, 0.2f + k * 0.052f), new Vector3(0.0006f, 0.003f, 0.034f));
                }
            RailTeeth(b, railTop, -0.14f, hgEnd);
            b.Cyl(Steel, new Vector3(0f, bore, hgEnd), new Vector3(0f, bore, barrelEnd), 0.011f, 18, false, false);
            b.Box(Metal, new Vector3(0f, bore + 0.006f, hgEnd + 0.03f), new Vector3(0.024f, 0.034f, 0.024f), 0.002f);
            b.Cyl(Metal, new Vector3(0f, bore, barrelEnd), new Vector3(0f, bore, barrelEnd + 0.07f), 0.019f, 8, true, true, 0.003f);
            for (int k = 0; k < 3; k++)
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Bore, new Vector3(side * 0.0172f, bore, barrelEnd + 0.014f + k * 0.019f), new Vector3(0.003f, 0.02f, 0.008f));
            b.Cyl(Bore, new Vector3(0f, bore, barrelEnd + 0.069f), new Vector3(0f, bore, barrelEnd + 0.0705f), 0.0068f, 12);
            // Bipod folded under the handguard.
            b.Box(Metal, new Vector3(0f, -0.002f, hgEnd - 0.015f), new Vector3(0.036f, 0.012f, 0.022f), 0.002f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Cyl(Metal, new Vector3(side * 0.013f, -0.004f, hgEnd - 0.02f), new Vector3(side * 0.013f, -0.004f, hgEnd - 0.2f), 0.0042f, 8);
                b.Box(Rubber, new Vector3(side * 0.013f, -0.004f, hgEnd - 0.205f), new Vector3(0.012f, 0.012f, 0.014f), 0.003f);
            }
            // Skeleton stock: top bar, lower bar, butt plate, cheek riser.
            b.Extrude(Polymer, new[] { P(-0.136f, 0.08f), P(-0.36f, 0.083f), P(-0.36f, 0.062f), P(-0.136f, 0.058f) }, -0.017f, 0.017f, 0.004f);
            b.Extrude(Polymer, new[] { P(-0.136f, 0.024f), P(-0.15f, 0.0f), P(-0.345f, -0.042f), P(-0.36f, -0.022f), P(-0.16f, 0.026f) }, -0.017f, 0.017f, 0.004f);
            b.Box(Polymer, new Vector3(0f, 0.018f, -0.36f), new Vector3(0.036f, 0.138f, 0.024f), 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.018f, -0.376f), new Vector3(0.04f, 0.142f, 0.01f), 0.003f);
            b.Box(Panel, new Vector3(0f, 0.092f, -0.27f), new Vector3(0.03f, 0.016f, 0.1f), 0.004f);
            b.Box(Glow, new Vector3(0f, 0.0845f, -0.2f), new Vector3(0.012f, 0.0008f, 0.1f));

            s.Box(Steel, new Vector3(0.0198f, 0.054f, 0.03f), new Vector3(0.0035f, 0.016f, 0.062f), 0.001f);
            s.Box(Polymer, new Vector3(-0.026f, 0.062f, 0.09f), new Vector3(0.012f, 0.009f, 0.009f), 0.002f);
            m.slideTravel = new Vector3(0f, 0f, -0.036f);

            g.Extrude(Metal, new[] { P(0.03f, -0.01f), P(0.094f, -0.01f), P(0.1f, -0.15f), P(0.036f, -0.154f) }, -0.013f, 0.013f, 0.002f);
            g.Extrude(Polymer, new[] { P(0.033f, -0.152f), P(0.104f, -0.148f), P(0.105f, -0.161f), P(0.032f, -0.165f) }, -0.0145f, 0.0145f, 0.002f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0132f, -0.08f, 0.066f), new Vector3(0.0008f, 0.08f, 0.006f));
            m.magEject = new Vector3(0f, -1f, 0.05f).normalized;
            m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.12f, 0.066f), new Vector3(0f, 1f, 0.05f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);

            float line = railTop + 0.021f, rearZ = -0.12f, frontZ = hgEnd - 0.012f;
            IronSights(ir, railTop, line, rearZ, frontZ);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, rearZ);
            m.ironRelief = 0.12f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, -0.01f);
            m.muzzle = new Vector3(0f, bore, barrelEnd + 0.072f);
            m.stock = new Vector3(0f, 0.018f, -0.382f);
            m.right = RightOnGrip(-0.05f, -0.024f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.016f, hgEnd - 0.15f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
        }

        // ------------------------------------------------------------------ auto shotgun

        /// <summary>Boxy semi-auto shotgun: 20-shell drum, short barrel under a heat shield, vertical foregrip.</summary>
        static void AutoShotgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.098f, bore = 0.055f;
            b.Extrude(Metal, new[] { P(-0.15f, 0f), P(0.17f, 0f), P(0.18f, 0.012f), P(0.18f, 0.085f), P(0.17f, 0.09f), P(-0.14f, 0.09f), P(-0.15f, 0.08f) }, -0.026f, 0.026f, 0.004f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Panel, new Vector3(side * 0.0262f, 0.05f, 0.0f), new Vector3(0.002f, 0.05f, 0.22f), 0.001f);
                b.Box(Glow, new Vector3(side * 0.0272f, 0.05f, 0.0f), new Vector3(0.0006f, 0.003f, 0.2f));
            }
            b.Box(Bore, new Vector3(0.0275f, 0.068f, 0.06f), new Vector3(0.001f, 0.016f, 0.06f));
            Grip(b, -0.06f, -0.01f);
            TriggerGuard(b, -0.06f, -0.011f);
            RailTeeth(b, railTop, -0.13f, 0.17f);
            // Short handguard, vertical foregrip.
            b.Extrude(Panel, new[] { P(0.18f, 0.02f), P(0.33f, 0.02f), P(0.34f, 0.03f), P(0.34f, 0.075f), P(0.33f, 0.085f), P(0.18f, 0.085f) }, -0.024f, 0.024f, 0.006f);
            b.Extrude(Polymer, new[] { P(0.25f, 0.022f), P(0.29f, 0.022f), P(0.287f, -0.07f), P(0.28f, -0.08f), P(0.262f, -0.08f), P(0.255f, -0.07f) }, -0.014f, 0.014f, 0.004f);
            for (int k = 0; k < 3; k++) b.Box(Rubber, new Vector3(0f, -0.005f - k * 0.022f, 0.271f), new Vector3(0.03f, 0.006f, 0.036f), 0.002f);
            // Barrel, heat shield, breaching teeth.
            b.Cyl(Steel, new Vector3(0f, bore, 0.34f), new Vector3(0f, bore, 0.46f), 0.0145f, 18, false, false);
            b.Box(Polymer, new Vector3(0f, bore + 0.018f, 0.4f), new Vector3(0.026f, 0.006f, 0.11f), 0.002f);
            for (int k = 0; k < 4; k++) b.Box(Glow, new Vector3(0f, bore + 0.0212f, 0.36f + k * 0.026f), new Vector3(0.014f, 0.0008f, 0.01f));
            b.Tube(Metal, Bore, new Vector3(0f, bore, 0.455f), new Vector3(0f, bore, 0.495f), 0.02f, 0.0125f, 18, 0.03f);
            for (int k = 0; k < 4; k++)
            {
                float a = (45f + k * 90f) * Mathf.Deg2Rad;
                b.Box(Metal, new Vector3(Mathf.Cos(a) * 0.016f, bore + Mathf.Sin(a) * 0.016f, 0.499f), new Vector3(0.007f, 0.007f, 0.01f), 0.001f);
            }
            // Stock.
            b.Extrude(Polymer, new[] { P(-0.15f, 0.088f), P(-0.37f, 0.084f), P(-0.385f, 0.07f), P(-0.385f, -0.05f), P(-0.36f, -0.055f), P(-0.24f, -0.02f), P(-0.15f, 0f) }, -0.02f, 0.02f, 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.016f, -0.391f), new Vector3(0.042f, 0.146f, 0.012f), 0.004f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0202f, 0.05f, -0.29f), new Vector3(0.0008f, 0.003f, 0.12f));

            s.Box(Polymer, new Vector3(-0.031f, 0.068f, 0.1f), new Vector3(0.012f, 0.01f, 0.012f), 0.002f);
            s.Box(Steel, new Vector3(0.0262f, 0.068f, 0.06f), new Vector3(0.003f, 0.014f, 0.05f), 0.001f);
            m.slideTravel = new Vector3(0f, 0f, -0.04f);

            // Drum magazine in front of the trigger guard.
            g.Box(Metal, new Vector3(0f, -0.012f, 0.085f), new Vector3(0.032f, 0.03f, 0.05f), 0.002f);
            g.Cyl(Metal, new Vector3(-0.032f, -0.075f, 0.085f), new Vector3(0.032f, -0.075f, 0.085f), 0.058f, 28, true, true, 0.006f);
            for (int side = -1; side <= 1; side += 2)
            {
                g.Torus(Glow, new Vector3(side * 0.0322f, -0.075f, 0.085f), Vector3.right, 0.04f, 0.0016f, 28, 4);
                g.Cyl(Polymer, new Vector3(side * 0.031f, -0.075f, 0.085f), new Vector3(side * 0.036f, -0.075f, 0.085f), 0.014f, 16, true, true, 0.001f);
            }
            m.magEject = new Vector3(0f, -1f, 0.05f).normalized;
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.138f, 0.085f), Vector3.forward, Vector3.down, 0.45f, 0.4f);

            float line = railTop + 0.02f;
            IronSights(ir, railTop, line, -0.1f, 0.16f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, -0.1f);
            m.ironRelief = 0.13f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, 0.02f);
            m.muzzle = new Vector3(0f, bore, 0.5f);
            m.loadPort = new Vector3(0f, -0.004f, 0.085f);
            m.stock = new Vector3(0f, 0.016f, -0.397f);
            m.right = RightOnGrip(-0.06f, -0.01f);
            m.left = HandGrip.Rod(new Vector3(0f, -0.032f, 0.271f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f, -1f, 0.8f);
        }

        // ------------------------------------------------------------------ light machine gun

        /// <summary>Belt-fed LMG: perforated barrel shroud, carry handle, feed cover with a rail, ammo box, folded bipod.</summary>
        static void Lmg(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.112f, bore = 0.05f;
            b.Extrude(Metal, new[] { P(-0.16f, 0f), P(0.16f, 0f), P(0.16f, 0.09f), P(-0.15f, 0.09f), P(-0.16f, 0.08f) }, -0.028f, 0.028f, 0.004f);
            b.Extrude(Panel, new[] { P(-0.1f, 0.088f), P(0.12f, 0.088f), P(0.12f, 0.106f), P(-0.08f, 0.106f), P(-0.1f, 0.1f) }, -0.026f, 0.026f, 0.004f);
            RailTeeth(b, railTop, -0.08f, 0.115f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0282f, 0.07f, 0.0f), new Vector3(0.0008f, 0.003f, 0.28f));
            b.Box(Bore, new Vector3(0.0283f, 0.045f, 0.05f), new Vector3(0.001f, 0.02f, 0.07f));
            // Perforated shroud round the barrel, carry handle over it.
            b.Cyl(Metal, new Vector3(0f, bore, 0.16f), new Vector3(0f, bore, 0.5f), 0.025f, 20, false, true, 0.003f);
            for (int k = 0; k < 8; k++)
            {
                float z = 0.19f + k * 0.04f;
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(Bore, new Vector3(side * 0.0252f, bore, z), new Vector3(0.002f, 0.01f, 0.022f));
                    b.Box(Glow, new Vector3(side * 0.0254f, bore, z), new Vector3(0.0006f, 0.004f, 0.018f));
                }
                b.Box(Bore, new Vector3(0f, bore + 0.0252f, z), new Vector3(0.01f, 0.002f, 0.022f));
            }
            b.Box(Polymer, new Vector3(0f, 0.122f, 0.2f), new Vector3(0.018f, 0.012f, 0.11f), 0.004f);
            b.Box(Polymer, new Vector3(0f, 0.098f, 0.16f), new Vector3(0.014f, 0.05f, 0.014f), 0.003f);
            b.Box(Polymer, new Vector3(0f, 0.098f, 0.245f), new Vector3(0.014f, 0.05f, 0.014f), 0.003f);
            b.Cyl(Steel, new Vector3(0f, bore, 0.5f), new Vector3(0f, bore, 0.56f), 0.011f, 16, false, false);
            b.Tube(Metal, Bore, new Vector3(0f, bore, 0.555f), new Vector3(0f, bore, 0.6f), 0.0145f, 0.007f, 16, 0.03f);
            for (int k = 0; k < 3; k++)
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Bore, new Vector3(side * 0.0142f, bore, 0.565f + k * 0.012f), new Vector3(0.002f, 0.009f, 0.005f));
            // Bipod folded along the shroud (in front of the foregrip).
            b.Box(Metal, new Vector3(0f, bore - 0.03f, 0.5f), new Vector3(0.04f, 0.012f, 0.022f), 0.002f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Cyl(Metal, new Vector3(side * 0.02f, bore - 0.032f, 0.495f), new Vector3(side * 0.02f, bore - 0.032f, 0.345f), 0.0045f, 8);
                b.Box(Rubber, new Vector3(side * 0.02f, bore - 0.032f, 0.34f), new Vector3(0.013f, 0.013f, 0.015f), 0.003f);
            }
            // Vertical foregrip under the shroud.
            b.Extrude(Polymer, new[] { P(0.28f, bore - 0.02f), P(0.32f, bore - 0.02f), P(0.317f, -0.06f), P(0.31f, -0.07f), P(0.292f, -0.07f), P(0.285f, -0.06f) }, -0.014f, 0.014f, 0.004f);
            for (int k = 0; k < 3; k++) b.Box(Rubber, new Vector3(0f, 0.004f - k * 0.022f, 0.301f), new Vector3(0.03f, 0.006f, 0.036f), 0.002f);
            Grip(b, -0.07f, -0.01f);
            TriggerGuard(b, -0.07f, -0.011f);
            // Stock.
            b.Extrude(Polymer, new[] { P(-0.16f, 0.088f), P(-0.38f, 0.085f), P(-0.395f, 0.07f), P(-0.395f, -0.055f), P(-0.37f, -0.06f), P(-0.26f, -0.03f), P(-0.16f, 0f) }, -0.022f, 0.022f, 0.005f);
            b.Box(Rubber, new Vector3(0f, 0.013f, -0.401f), new Vector3(0.046f, 0.152f, 0.012f), 0.004f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0222f, 0.05f, -0.3f), new Vector3(0.0008f, 0.003f, 0.12f));

            s.Box(Polymer, new Vector3(0.033f, 0.05f, 0.07f), new Vector3(0.012f, 0.01f, 0.012f), 0.002f);
            s.Box(Steel, new Vector3(0.0285f, 0.05f, 0.04f), new Vector3(0.003f, 0.012f, 0.05f), 0.001f);
            m.slideTravel = new Vector3(0f, 0f, -0.03f);

            // Ammo box under the receiver, with a glowing round counter strip.
            g.Box(Metal, new Vector3(0f, -0.006f, 0.075f), new Vector3(0.04f, 0.014f, 0.06f), 0.002f);
            g.Box(Panel, new Vector3(0f, -0.07f, 0.075f), new Vector3(0.07f, 0.12f, 0.11f), 0.006f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0352f, -0.07f, 0.075f), new Vector3(0.0008f, 0.08f, 0.006f));
            g.Box(Polymer, new Vector3(0f, -0.132f, 0.075f), new Vector3(0.05f, 0.006f, 0.03f), 0.002f);
            m.magEject = Vector3.down;
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.138f, 0.075f), Vector3.forward, Vector3.down, 0.45f, 0.4f);

            float line = railTop + 0.021f;
            IronSights(ir, railTop, line, -0.07f, 0.105f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, -0.07f);
            m.ironRelief = 0.15f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, 0.0f);
            m.muzzle = new Vector3(0f, bore, 0.602f);
            m.stock = new Vector3(0f, 0.013f, -0.407f);
            m.right = RightOnGrip(-0.07f, -0.01f);
            m.left = HandGrip.Rod(new Vector3(0f, -0.022f, 0.301f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f, -1f, 0.8f);
        }

        // ------------------------------------------------------------------ railgun

        /// <summary>Bullpup coil railgun: twin rails with glowing inner faces wrapped in copper coils, capacitor pack behind the grip.</summary>
        static void Railgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.112f, bore = 0.055f;
            b.Extrude(Metal, new[] { P(-0.33f, 0f), P(0.12f, 0f), P(0.14f, 0.02f), P(0.14f, 0.095f), P(0.12f, 0.106f), P(-0.3f, 0.106f), P(-0.33f, 0.09f) }, -0.03f, 0.03f, 0.006f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Panel, new Vector3(side * 0.0302f, 0.05f, -0.12f), new Vector3(0.002f, 0.062f, 0.3f), 0.001f);
                b.Box(Bore, new Vector3(side * 0.0314f, 0.05f, -0.2f), new Vector3(0.001f, 0.034f, 0.104f));
                for (int k = 0; k < 4; k++) b.Box(Glow, new Vector3(side * 0.0318f, 0.05f, -0.24f + k * 0.026f), new Vector3(0.0008f, 0.028f, 0.016f));
                b.Box(Glow, new Vector3(side * 0.0312f, 0.09f, 0.0f), new Vector3(0.0008f, 0.003f, 0.2f));
            }
            Grip(b, 0.04f, 0f);
            TriggerGuard(b, 0.04f, -0.001f);
            b.Box(Rubber, new Vector3(0f, 0.05f, -0.336f), new Vector3(0.056f, 0.112f, 0.012f), 0.004f);
            b.Box(Panel, new Vector3(0f, 0.113f, -0.22f), new Vector3(0.034f, 0.014f, 0.14f), 0.005f);
            RailTeeth(b, railTop, -0.14f, 0.1f);
            // The rails: blocks at both ends, two bars with glowing inner faces, copper coils.
            b.Box(Metal, new Vector3(0f, bore, 0.155f), new Vector3(0.05f, 0.062f, 0.03f), 0.004f);
            b.Box(Metal, new Vector3(0f, bore, 0.61f), new Vector3(0.05f, 0.058f, 0.03f), 0.004f);
            b.Box(Bore, new Vector3(0f, bore, 0.6255f), new Vector3(0.014f, 0.014f, 0.002f));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Metal, new Vector3(0f, bore + side * 0.018f, 0.385f), new Vector3(0.02f, 0.012f, 0.44f), 0.002f);
                b.Box(Glow, new Vector3(0f, bore + side * 0.0116f, 0.385f), new Vector3(0.009f, 0.0012f, 0.43f));
            }
            for (int k = 0; k < 5; k++)
            {
                float z = 0.22f + k * 0.08f;
                b.Torus(Brass, new Vector3(0f, bore, z), Vector3.forward, 0.027f, 0.0048f, 24, 8);
                b.Torus(Brass, new Vector3(0f, bore, z + 0.012f), Vector3.forward, 0.027f, 0.0048f, 24, 8);
                b.Torus(Glow, new Vector3(0f, bore, z + 0.024f), Vector3.forward, 0.027f, 0.0016f, 24, 4);
            }
            // Fore end under the rails for the left hand.
            b.Extrude(Polymer, new[] { P(0.14f, -0.005f), P(0.32f, 0.012f), P(0.325f, 0.024f), P(0.32f, 0.03f), P(0.14f, 0.03f) }, -0.022f, 0.022f, 0.005f);

            s.Box(Steel, new Vector3(0.031f, 0.076f, -0.02f), new Vector3(0.004f, 0.012f, 0.04f), 0.001f);
            s.Box(Glow, new Vector3(0.0332f, 0.076f, -0.02f), new Vector3(0.0006f, 0.004f, 0.03f));
            m.slideTravel = new Vector3(0f, 0f, -0.02f);

            // Capacitor pack behind the grip (bullpup).
            g.Box(Panel, new Vector3(0f, -0.028f, -0.1f), new Vector3(0.042f, 0.07f, 0.064f), 0.004f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0212f, -0.032f, -0.1f), new Vector3(0.0008f, 0.046f, 0.04f));
            g.Box(Metal, new Vector3(0f, -0.065f, -0.1f), new Vector3(0.046f, 0.006f, 0.068f), 0.002f);
            m.magEject = Vector3.down;
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.072f, -0.1f), Vector3.forward, Vector3.down, 0.45f, 0.4f);

            float line = railTop + 0.021f;
            IronSights(ir, railTop, line, -0.13f, 0.09f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, -0.13f);
            m.ironRelief = 0.12f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, -0.06f);
            m.muzzle = new Vector3(0f, bore, 0.628f);
            m.stock = new Vector3(0f, 0.05f, -0.342f);
            m.right = RightOnGrip(0.04f, 0f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.012f, 0.26f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
        }

        // ------------------------------------------------------------------ plasma rifle

        /// <summary>Sleek one-piece shell from butt to fore end, glowing plasma conduits down the sides, finned heat-sink barrel.</summary>
        static void PlasmaRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.101f, bore = 0.05f;
            b.Extrude(Panel, new[] { P(-0.36f, 0.02f), P(-0.345f, -0.042f), P(-0.32f, -0.046f), P(-0.22f, -0.018f), P(-0.12f, 0f), P(0.2f, 0f), P(0.3f, 0.02f),
                                     P(0.345f, 0.045f), P(0.3f, 0.085f), P(0.12f, 0.095f), P(-0.15f, 0.095f), P(-0.3f, 0.086f), P(-0.36f, 0.07f) }, -0.024f, 0.024f, 0.008f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Bore, new Vector3(side * 0.0242f, 0.05f, 0.06f), new Vector3(0.0012f, 0.032f, 0.15f));
                b.Cyl(Glow, new Vector3(side * 0.0236f, 0.05f, -0.0f), new Vector3(side * 0.0236f, 0.05f, 0.125f), 0.0105f, 14, true, true, 0.002f);
                b.Box(Glow, new Vector3(side * 0.0243f, 0.08f, -0.06f), new Vector3(0.0008f, 0.0025f, 0.3f));
                b.Box(Metal, new Vector3(side * 0.0245f, 0.03f, -0.25f), new Vector3(0.002f, 0.03f, 0.08f), 0.001f);
            }
            RailTeeth(b, railTop, -0.12f, 0.15f);
            // Finned heat sink and a glowing emitter at the muzzle.
            b.Cyl(Metal, new Vector3(0f, bore, 0.3f), new Vector3(0f, bore, 0.45f), 0.012f, 16, false, false);
            for (int k = 0; k < 6; k++) b.Cyl(Metal, new Vector3(0f, bore, 0.352f + k * 0.018f), new Vector3(0f, bore, 0.358f + k * 0.018f), 0.022f, 18, true, true, 0.001f);
            b.Tube(Steel, Glow, new Vector3(0f, bore, 0.45f), new Vector3(0f, bore, 0.47f), 0.016f, 0.009f, 18, 0.01f);
            Grip(b, -0.05f, -0.01f);
            TriggerGuard(b, -0.05f, -0.011f);
            b.Box(Rubber, new Vector3(0f, 0.014f, -0.366f), new Vector3(0.044f, 0.11f, 0.012f), 0.004f);

            s.Box(Polymer, new Vector3(0f, 0.098f, -0.135f), new Vector3(0.03f, 0.006f, 0.012f), 0.0015f);
            m.slideTravel = new Vector3(0f, 0f, -0.025f);

            // Energy cell in front of the trigger guard.
            g.Extrude(Metal, new[] { P(0.04f, 0.002f), P(0.09f, 0.002f), P(0.095f, -0.08f), P(0.045f, -0.085f) }, -0.013f, 0.013f, 0.002f);
            g.Extrude(Polymer, new[] { P(0.043f, -0.083f), P(0.099f, -0.078f), P(0.1f, -0.09f), P(0.042f, -0.095f) }, -0.0145f, 0.0145f, 0.002f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0132f, -0.04f, 0.067f), new Vector3(0.0008f, 0.05f, 0.02f));
            m.magEject = new Vector3(0f, -1f, 0.06f).normalized;
            m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.07f, 0.068f), new Vector3(0f, 1f, 0.06f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);

            float line = railTop + 0.021f;
            IronSights(ir, railTop, line, -0.11f, 0.14f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, -0.11f);
            m.ironRelief = 0.12f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, 0.0f);
            m.muzzle = new Vector3(0f, bore, 0.472f);
            m.stock = new Vector3(0f, 0.014f, -0.372f);
            m.right = RightOnGrip(-0.05f, -0.01f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.02f, 0.24f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
        }

        // ------------------------------------------------------------------ knife

        /// <summary>Tactical knife: clip-point blade with a glowing edge, guard, ribbed rubber handle, one hand.</summary>
        static void Knife(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Blade;
            b.Push(Vector3.zero, Quaternion.identity, new Vector3(1f, 1.25f, 1f));
            b.Cyl(Rubber, new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0f, 0.0f), 0.0125f, 14, false, false);
            for (int k = 0; k < 5; k++) b.Cyl(Polymer, new Vector3(0f, 0f, -0.088f + k * 0.019f), new Vector3(0f, 0f, -0.083f + k * 0.019f), 0.0132f, 14, false, false);
            b.Cyl(Metal, new Vector3(0f, 0f, -0.114f), new Vector3(0f, 0f, -0.1f), 0.0138f, 14, true, false, 0.003f);
            b.Pop();
            b.Box(Metal, new Vector3(0f, 0.0f, 0.004f), new Vector3(0.012f, 0.046f, 0.008f), 0.002f);
            b.Box(Glow, new Vector3(0f, 0.0f, -0.1155f), new Vector3(0.006f, 0.006f, 0.001f));
            // Blade: flat ground, clip point, glowing edge along the belly.
            b.Extrude(Steel, new[] { P(0.008f, 0.012f), P(0.105f, 0.012f), P(0.13f, 0.006f), P(0.172f, -0.002f), P(0.155f, -0.009f), P(0.11f, -0.016f), P(0.008f, -0.016f) }, -0.0019f, 0.0019f, 0.0012f);
            b.Box(Glow, new Vector3(0f, -0.0158f, 0.06f), new Vector3(0.0009f, 0.0012f, 0.1f));
            b.Box(Bore, new Vector3(0f, 0.004f, 0.05f), new Vector3(0.0042f, 0.0016f, 0.07f));
            m.muzzle = new Vector3(0f, -0.002f, 0.172f);
            m.stock = new Vector3(0f, 0f, -0.115f);
            m.right = HandGrip.Rod(new Vector3(0f, 0f, -0.05f), Vector3.forward, new Vector3(1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
        }
    }
}
