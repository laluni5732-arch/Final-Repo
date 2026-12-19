using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Mechanic shops: an open drive-in bay on the ground floor (the roll-up door is up), a two-post lift, tool chests,
    /// tyre stacks and a workbench, and the mechanic behind the counter (<see cref="Vehicles.MechanicShop"/>). Drive one of
    /// your cars in, talk to the mechanic, and restyle or upgrade it. Planned with the dealerships and garages
    /// (<see cref="PlanService"/>); everything here uses the interiors' own random numbers.
    /// </summary>
    public partial class CyberpunkCityGenerator
    {
        [Range(0, 6), Tooltip("Mechanic shops in the city (where players customise and upgrade the cars they own).")]
        public int mechanicShops = 3;

        static readonly Color MechanicOrange = new Color(1f, 0.55f, 0.2f);

        void FurnishMechanic(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var epoxy = Mt(new Color(0.11f, 0.115f, 0.125f), 0.1f, 0.55f);
            var yellow = Mt(new Color(0.85f, 0.62f, 0.05f), 0.2f, 0.5f);
            var red = Mt(new Color(0.55f, 0.05f, 0.04f), 0.4f, 0.55f);
            var steel = SteelMat;
            var dark = Mt(new Color(0.05f, 0.05f, 0.055f), 0.5f, 0.4f);
            var peg = Mt(new Color(0.42f, 0.3f, 0.18f), 0f, 0.3f);
            var orange = Gl(MechanicOrange, 4.5f);
            var white = Gl(new Color(0.95f, 0.97f, 1f), 3.5f);

            // Epoxy floor with the bay painted on it.
            RBox(b, r, 0f, D * 0.5f, 0f, W - 0.1f, 0.012f, D - 0.1f, epoxy, false);
            float bayZ = r.lift.y, bayL = 6.4f;
            for (int s = -1; s <= 1; s += 2)
                RBox(b, r, s * 1.7f, bayZ, 0.012f, 0.12f, 0.004f, bayL, yellow, false);
            RBox(b, r, 0f, bayZ + bayL * 0.5f + 0.1f, 0.012f, 3.52f, 0.004f, 0.16f, yellow, false);

            // Two-post lift either side of the bay, arms folded down, crossbar overhead.
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * 2.35f, bayZ, 0f, 0.38f, 3.7f, 0.38f, yellow);
                RBox(b, r, s * 2.35f, bayZ, 0f, 0.7f, 0.06f, 0.7f, dark, false);
                RBox(b, r, s * 1.75f, bayZ - 0.9f, 0.18f, 0.9f, 0.1f, 0.12f, steel, false);
                RBox(b, r, s * 1.75f, bayZ + 0.9f, 0.18f, 0.9f, 0.1f, 0.12f, steel, false);
            }
            RBox(b, r, 0f, bayZ, 3.7f, 5.1f, 0.22f, 0.3f, yellow, false);

            // Red tool chests down the left wall, drawers lined in black.
            float chestX = -W * 0.5f + 0.42f;
            for (int i = 0; i < 3; i++)
            {
                float z = 1.6f + i * 1.35f;
                if (z > D - 2f) break;
                RBox(b, r, chestX, z, 0f, 0.7f, 1.05f, 1.2f, red);
                for (int k = 1; k < 5; k++) RBox(b, r, chestX + 0.355f, z, k * 0.2f, 0.01f, 0.015f, 1.1f, dark, false);
                RBox(b, r, chestX, z, 1.05f, 0.72f, 0.03f, 1.22f, steel, false);
            }

            // Workbench and pegboard on the back wall, an orange light strip above.
            RBox(b, r, -W * 0.18f, D - 0.45f, 0f, 3.6f, 0.92f, 0.75f, steel);
            RBox(b, r, -W * 0.18f, D - 0.06f, 1.2f, 3.6f, 1.3f, 0.03f, peg, false);
            for (int k = 0; k < 7; k++)
                RBox(b, r, -W * 0.18f - 1.5f + k * 0.5f, D - 0.09f, 1.5f + (k % 3) * 0.3f, 0.06f, 0.32f + (k % 2) * 0.12f, 0.03f, dark, false);
            RBox(b, r, 0f, D - 0.05f, H - 0.9f, W - 0.6f, 0.07f, 0.03f, orange, false);

            // Tyre stacks and oil drums by the right wall; a compressor.
            var tire = CityRuntimeMaterials.Tire != null ? CityRuntimeMaterials.Tire : dark;
            for (int t = 0; t < 2; t++)
            {
                var basePos = r.P(W * 0.5f - 0.75f, 1.3f + t * 0.85f, 0f);
                int n = 4 - t;
                for (int k = 0; k < n; k++)
                    b.AddPrism(basePos + Vector3.up * (k * 0.25f), 0.34f, 0.24f, 10, tire, tire, Vector2.one, Vector2.zero);
                r.colliders.Add(new Bounds(basePos + Vector3.up * (n * 0.125f), new Vector3(0.68f, n * 0.25f, 0.68f)));
            }
            for (int k = 0; k < 2; k++)
            {
                var drum = r.P(W * 0.5f - 0.6f, D - 0.7f - k * 0.7f, 0f);
                b.AddPrism(drum, 0.3f, 0.9f, 12, k == 0 ? Mt(new Color(0.05f, 0.15f, 0.45f), 0.4f, 0.5f) : red, dark, Vector2.one, Vector2.zero);
                r.colliders.Add(new Bounds(drum + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f)));
            }
            RBox(b, r, W * 0.5f - 0.7f, D * 0.5f + 0.6f, 0f, 0.6f, 0.8f, 0.9f, Mt(new Color(0.75f, 0.2f, 0.05f), 0.3f, 0.5f));

            // The mechanic's counter, between them and the bay.
            float kx = r.keeper.x, kz = r.keeper.y;
            RBox(b, r, kx - 1.0f, kz, 0f, 0.6f, 1.05f, 2.0f, dark);
            RBox(b, r, kx - 1.0f, kz, 1.05f, 0.72f, 0.05f, 2.1f, steel, false);
            RBox(b, r, kx - 1.32f, kz, 0.55f, 0.02f, 0.05f, 1.8f, orange, false);

            // Rolled-up door drum over the opening (inside), work lights over the bay.
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            b.AddBox(door - r.n * (WallT + 0.3f) + Vector3.up * (r.doorH + 0.32f), AxisSize(r.right, r.n, r.doorW + 0.5f, 0.6f, 0.6f), DarkMetal, 0f);
            for (int k = -1; k <= 1; k += 2)
                RBox(b, r, k * 0.9f, bayZ, H - 0.12f, 0.25f, 0.06f, bayL - 0.6f, white, false);

            // As bright as the public garages: a well-lit bay, the bench and the back wall.
            RLight(r, 0f, bayZ, H - 0.5f, new Color(0.95f, 0.97f, 1f), 4.8f, Mathf.Max(W, D) * 0.8f);
            RLight(r, 0f, Mathf.Min(D - 1.5f, bayZ + bayL * 0.5f + 1.2f), H - 0.6f, new Color(0.95f, 0.97f, 1f), 2.6f, Mathf.Max(W, D) * 0.6f);
            RLight(r, -W * 0.18f, D - 1.2f, 2.6f, new Color(1f, 0.75f, 0.5f), 2f, 6f);
            RLight(r, kx - 0.6f, kz, 2.8f, MechanicOrange, 1.2f, 5f);
        }

        /// <summary>The shop's world objects: driveway ramp, the mechanic, sign, map marker.</summary>
        void FinishMechanic(GameObject building, Room r)
        {
            var parent = building.transform;
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            _doorways.Add(door + r.right * 1.8f);
            _doorways.Add(door - r.right * 1.8f);
            _driveways.Add(new Vector4(door.x, door.z, r.curb.x, r.curb.z));
            if (addColliders)
            {
                var low = r.curb + r.n * 1.3f;
                var high = r.curb + Vector3.up * Curb;
                var slope = (high - low).normalized;
                var ramp = new GameObject("Driveway Ramp");
                ramp.transform.SetParent(parent, true);
                var rot = Quaternion.LookRotation(slope, Vector3.up);
                ramp.transform.SetPositionAndRotation((low + high) * 0.5f - (rot * Vector3.up) * 0.15f, rot);
                var bc = ramp.AddComponent<BoxCollider>();
                bc.size = new Vector3(r.doorW + 1f, 0.3f, Vector3.Distance(low, high) + 0.02f);
            }
            Vehicles.MechanicShop.Create(parent, r.shopNumber, seed, r.P(r.keeper.x, r.keeper.y, 0f), r.keeperFacing,
                door, r.n, Mathf.Clamp(r.faceWidth - 3f, 4.5f, 7.5f), r.P(0f, r.lift.y, 0f), Quaternion.LookRotation(r.fwd, Vector3.up));
        }
    }
}
