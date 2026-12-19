using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// The film car: the same body as a traffic car, but open below the windows so a camera inside sees a real
    /// cabin (floor and footwells, door cards, a full dashboard with glovebox and centre stack, seat cushions,
    /// a console with the shifter, pedals, belts and the pillars' inner trim). Only the story films use it; the
    /// traffic cars keep their cheaper closed mesh.
    /// </summary>
    public static partial class CityCarFactory
    {
        static readonly Dictionary<Kind, Model> FilmCache = new Dictionary<Kind, Model>();

        /// <summary>The film version of a body type (built on first use). Motorbikes have no cabin: the normal model.</summary>
        public static Model GetFilm(Kind kind)
        {
            if (kind == Kind.Motorcycle) return Get(kind);
            if (FilmCache.TryGetValue(kind, out var m) && m != null && m.body != null && m.wheel != null) return m;
            m = BuildModel(kind, true);
            FilmCache[kind] = m;
            return m;
        }

        // ---- where the cabin is open

        /// <summary>Front edge of the open cabin: under the dashboard, ahead of the pedals.</summary>
        static float HoleFrontZ(Spec s) => DashRearZ(s) + 0.22f;

        /// <summary>Rear edge: far enough behind the last row that its reclined back stays in front of the wall.</summary>
        static float HoleRearZ(Spec s) => HasRearSeats(s) ? RearSeatZ(s) - 0.42f : EyeZ(s) + 0.18f - 0.45f;

        /// <summary>Where the parcel shelf starts (it runs under the rear seat's back).</summary>
        static float ShelfFrontZ(Spec s) => HasRearSeats(s) ? HoleRearZ(s) + 0.12f : HoleRearZ(s);

        static bool InHole(Spec s, float z, float u) => u > U4 && u < 1f - U4 && z < HoleFrontZ(s) && z > HoleRearZ(s);

        static float FloorBase(Spec s) => s.yBottom + 0.06f;

        /// <summary>The floor (carpet), rising into a toe board under the dashboard.</summary>
        static float FloorAt(Spec s, float z)
        {
            float f = FloorBase(s), zF = HoleFrontZ(s), toe = zF - 0.3f;
            return z > toe ? Mathf.Lerp(f, f + 0.22f, Mathf.InverseLerp(toe, zF, z)) : f;
        }

        /// <summary>Inner face of the doors.</summary>
        static float DoorX(Spec s, float z) => TubTopHalf(s, z) * 0.985f - 0.055f;

        /// <summary>Top of the wheelhouse inside the cabin at <paramref name="z"/> (at or under the floor away from the arches).</summary>
        static float ArchTop(Spec s, float z) => BottomY(s, z) + 0.06f;

        static float WheelhouseX(Spec s) => s.WheelX - s.tireW * 0.5f - 0.04f;

        static void AddSlices(List<float> z, params float[] extra)
        {
            z.AddRange(extra);
            z.Sort((a, c) => c.CompareTo(a));
            for (int i = z.Count - 1; i > 0; i--) if (z[i - 1] - z[i] < 0.0015f) z.RemoveAt(i);
        }

        /// <summary>A flat quad facing <paramref name="facing"/>, whatever order the corners come in (around the edge).</summary>
        static void Face(MB b, Slot slot, Vector3 a, Vector3 c1, Vector3 c2, Vector3 d, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(c1 - a, d - a), facing) <= 0f) b.FlatQuad(slot, a, c1, c2, d);
            else b.FlatQuad(slot, a, d, c2, c1);
        }

        // Carpet uses the underbody's slot (it is never seen from outside); the film display gives it a carpet material.
        const Slot Carpet = Slot.Under;

        static void FilmInterior(MB b, Spec s)
        {
            float yB = s.yBelt, top = yB + 0.028f, sill = yB + 0.006f;
            float zF = HoleFrontZ(s), zR = HoleRearZ(s);
            float hipY = yB - 0.42f, hipZ = EyeZ(s) + 0.18f;
            float dashR = DashRearZ(s);
            float floor = FloorBase(s);
            float wx = WheelhouseX(s);

            // ---- the shell, facing in: floor, wheelhouses, door cards, sills
            const int n = 36;
            for (int i = 0; i < n; i++)
            {
                float z0 = Mathf.Lerp(zF, zR, i / (float)n), z1 = Mathf.Lerp(zF, zR, (i + 1) / (float)n);
                float f0 = FloorAt(s, z0), f1 = FloorAt(s, z1);
                float x0 = DoorX(s, z0), x1 = DoorX(s, z1);
                float a0 = ArchTop(s, z0), a1 = ArchTop(s, z1);
                bool arch = Mathf.Max(a0, a1) > floor + 0.01f;
                float fx0 = arch ? Mathf.Min(wx, x0) : x0, fx1 = arch ? Mathf.Min(wx, x1) : x1;
                Face(b, Carpet, new Vector3(-fx0, f0, z0), new Vector3(-fx1, f1, z1), new Vector3(fx1, f1, z1), new Vector3(fx0, f0, z0), Vector3.up);
                for (int side = -1; side <= 1; side += 2)
                {
                    var inward = Vector3.right * -side;
                    // Door card, from the floor (or the wheelhouse) up to the sill.
                    float b0 = arch ? Mathf.Max(f0, a0) : f0, b1 = arch ? Mathf.Max(f1, a1) : f1;
                    Face(b, Slot.Cabin, new Vector3(side * x0, b0, z0), new Vector3(side * x1, b1, z1), new Vector3(side * x1, sill, z1), new Vector3(side * x0, sill, z0), inward);
                    // Sill, out to the window's foot.
                    float o0 = TubTopHalf(s, z0) * 0.985f, o1 = TubTopHalf(s, z1) * 0.985f;
                    Face(b, Slot.Trim, new Vector3(side * x0, sill, z0), new Vector3(side * x1, sill, z1), new Vector3(side * o1, sill, z1), new Vector3(side * o0, sill, z0), Vector3.up);
                    if (arch && fx0 < x0 - 0.005f)
                    {
                        // The rear wheelhouse: its inner wall, its top, and a liner facing the wheel.
                        float h0 = Mathf.Max(f0, a0), h1 = Mathf.Max(f1, a1);
                        Face(b, Carpet, new Vector3(side * fx0, f0, z0), new Vector3(side * fx1, f1, z1), new Vector3(side * fx1, h1, z1), new Vector3(side * fx0, h0, z0), inward);
                        Face(b, Carpet, new Vector3(side * fx0, h0, z0), new Vector3(side * fx1, h1, z1), new Vector3(side * x1, h1, z1), new Vector3(side * x0, h0, z0), Vector3.up);
                        Face(b, Slot.Under, new Vector3(side * x0, s.yBottom, z0), new Vector3(side * x1, s.yBottom, z1), new Vector3(side * x1, h1, z1), new Vector3(side * x0, h0, z0), -inward);
                    }
                }
            }
            // Firewall over the toe board, and the wall behind the last row (both up to the shelf / dash floor).
            float fxF = DoorX(s, zF), fxR = DoorX(s, zR);
            Face(b, Slot.Cabin, new Vector3(-fxF, FloorAt(s, zF), zF), new Vector3(fxF, FloorAt(s, zF), zF), new Vector3(fxF, top, zF), new Vector3(-fxF, top, zF), Vector3.back);
            Face(b, Slot.Cabin, new Vector3(-fxR, floor, zR), new Vector3(fxR, floor, zR), new Vector3(fxR, top, zR), new Vector3(-fxR, top, zR), Vector3.forward);

            // ---- dashboard, below the top the traffic car already has
            float hwD = DoorX(s, dashR);
            float lowBottom = yB - 0.3f;
            b.Box(Slot.Cabin, new Vector3(0f, (lowBottom + yB + 0.012f) * 0.5f, (dashR + zF) * 0.5f), new Vector3(hwD * 2f, yB + 0.012f - lowBottom, zF - dashR));
            // Knee bolster on the driver's side, glovebox on the passenger's.
            b.Box(Slot.Cabin, new Vector3(-0.36f, yB - 0.21f, dashR - 0.025f), new Vector3(0.44f, 0.15f, 0.06f), Quaternion.Euler(-12f, 0f, 0f));
            b.Box(Slot.Trim, new Vector3(0.4f, yB - 0.12f, dashR - 0.004f), new Vector3(0.4f, 0.15f, 0.01f));
            b.Box(Slot.Chrome, new Vector3(0.4f, yB - 0.06f, dashR - 0.012f), new Vector3(0.09f, 0.012f, 0.012f));
            // Air vents along the dash face.
            foreach (float vx in new[] { -0.64f, -0.1f, 0.1f, 0.64f })
                b.Box(Slot.Trim, new Vector3(vx, yB + 0.055f, dashR - 0.003f), new Vector3(0.13f, 0.045f, 0.008f));
            // Centre stack: climate panel and its knobs.
            b.Box(Slot.Cabin, new Vector3(0f, yB - 0.12f, dashR - 0.045f), new Vector3(0.27f, 0.27f, 0.1f));
            b.Box(Slot.Screen, new Vector3(0f, yB - 0.05f, dashR - 0.097f), new Vector3(0.17f, 0.05f, 0.004f));
            for (int k = -1; k <= 1; k += 2)
                b.Box(Slot.Chrome, new Vector3(k * 0.085f, yB - 0.14f, dashR - 0.1f), new Vector3(0.045f, 0.045f, 0.02f));
            b.Box(Slot.Trim, new Vector3(0f, yB - 0.21f, dashR - 0.096f), new Vector3(0.2f, 0.04f, 0.006f));
            // Pedals on the toe board (driver's side), a little more upright than the board.
            float pz = zF - 0.12f;
            float slope = Mathf.Atan2(0.22f, 0.3f) * Mathf.Rad2Deg;
            b.Box(Slot.Chrome, new Vector3(-0.27f, FloorAt(s, pz) + 0.07f, pz - 0.03f), new Vector3(0.05f, 0.12f, 0.012f), Quaternion.Euler(90f - slope - 20f, 0f, 0f));
            b.Box(Slot.Trim, new Vector3(-0.43f, FloorAt(s, pz) + 0.12f, pz - 0.09f), new Vector3(0.09f, 0.07f, 0.014f), Quaternion.Euler(90f - slope - 30f, 0f, 0f));

            // ---- centre console with the shifter and the armrest, on the tunnel
            float conFront = dashR - 0.05f, conRear = hipZ - 0.24f, conTop = yB - 0.2f;
            b.Box(Carpet, new Vector3(0f, floor + 0.07f, (zF - 0.2f + zR + 0.3f) * 0.5f), new Vector3(0.28f, 0.14f, zF - 0.2f - zR - 0.3f));   // the tunnel
            b.Box(Slot.Cabin, new Vector3(0f, (floor + conTop) * 0.5f, (conFront + conRear) * 0.5f), new Vector3(0.21f, conTop - floor, conFront - conRear));
            b.Box(Slot.Seat, new Vector3(0f, conTop + 0.035f, conRear + 0.17f), new Vector3(0.23f, 0.07f, 0.34f));
            float shZ = (conFront + conRear + 0.34f) * 0.5f + 0.06f;
            b.Box(Slot.Trim, new Vector3(0f, conTop + 0.02f, shZ), new Vector3(0.1f, 0.04f, 0.13f));
            b.Box(Slot.Chrome, new Vector3(0f, conTop + 0.08f, shZ), new Vector3(0.022f, 0.1f, 0.022f), Quaternion.Euler(-10f, 0f, 0f));
            b.Box(Slot.Trim, new Vector3(0f, conTop + 0.14f, shZ + 0.01f), new Vector3(0.045f, 0.04f, 0.055f));
            for (int k = 0; k < 2; k++)
                b.Box(Slot.Trim, new Vector3(0f, conTop + 0.002f, shZ - 0.12f - k * 0.085f), new Vector3(0.075f, 0.006f, 0.075f));

            // ---- seats: cushions, the gap at the foot of the backs, pedestals, buckles
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                b.Box(Slot.Seat, new Vector3(x, hipY - 0.135f, hipZ + 0.12f), new Vector3(0.46f, 0.13f, 0.52f), Quaternion.Euler(-5f, 0f, 0f));
                for (int k = -1; k <= 1; k += 2)
                    b.Box(Slot.Seat, new Vector3(x + k * 0.235f, hipY - 0.11f, hipZ + 0.1f), new Vector3(0.07f, 0.14f, 0.5f), Quaternion.Euler(-5f, 0f, 0f));
                b.Box(Slot.Seat, new Vector3(x, hipY - 0.05f, hipZ - 0.16f), new Vector3(0.5f, 0.13f, 0.12f), Quaternion.Euler(-18f, 0f, 0f));
                float baseTop = hipY - 0.2f;
                b.Box(Slot.Trim, new Vector3(x, (floor + baseTop) * 0.5f, hipZ + 0.1f), new Vector3(0.36f, baseTop - floor, 0.42f));
                // The buckle, on the side by the console.
                float bx = x - Mathf.Sign(x) * 0.29f;
                b.Box(Slot.Trim, new Vector3(bx, hipY - 0.06f, hipZ - 0.1f), new Vector3(0.03f, 0.13f, 0.035f), Quaternion.Euler(-20f, 0f, 0f));
                b.Box(Slot.Chrome, new Vector3(bx, hipY + 0.01f, hipZ - 0.125f), new Vector3(0.034f, 0.035f, 0.04f), Quaternion.Euler(-20f, 0f, 0f));
            }
            if (HasRearSeats(s))
            {
                float rz = RearSeatZ(s), ry = hipY + 0.02f;
                float half = Mathf.Min(DoorX(s, rz), wx) - 0.03f;
                b.Box(Slot.Seat, new Vector3(0f, ry - 0.135f, rz + 0.12f), new Vector3(half * 2f, 0.13f, 0.52f), Quaternion.Euler(-5f, 0f, 0f));
                b.Box(Slot.Seat, new Vector3(0f, ry - 0.05f, rz - 0.16f), new Vector3(half * 2f, 0.13f, 0.12f), Quaternion.Euler(-22f, 0f, 0f));
                float front = rz + 0.37f, ft = ry - 0.2f, fb = FloorAt(s, front);
                b.Box(Slot.Seat, new Vector3(0f, (fb + ft) * 0.5f, front - 0.02f), new Vector3(half * 2f - 0.04f, ft - fb, 0.05f));
                // A seam down the middle of the bench (two seats' worth).
                b.Box(Slot.Trim, new Vector3(0f, ry - 0.068f, rz + 0.12f), new Vector3(0.012f, 0.006f, 0.48f), Quaternion.Euler(-5f, 0f, 0f));
            }

            // ---- doors: armrests, pulls, fabric inserts, speakers, window switches
            float bp = s.bPillarZ;
            var doors = new List<(float a, float c)>();   // front edge, rear edge (inside the open cabin)
            if (s.fourDoors && HasRearSeats(s))
            {
                doors.Add((zF - 0.05f, bp + 0.05f));
                doors.Add((bp - 0.05f, Mathf.Max(zR + 0.15f, s.RearAxle + s.ArchR + 0.08f)));
            }
            else doors.Add((zF - 0.05f, Mathf.Max(zR + 0.15f, bp - 0.1f)));
            for (int side = -1; side <= 1; side += 2)
            {
                for (int d = 0; d < doors.Count; d++)
                {
                    var (za, zc) = doors[d];
                    if (za - zc < 0.25f) continue;
                    float mid = (za + zc) * 0.5f, len = za - zc;
                    float dx = side * DoorX(s, mid);
                    b.Box(Slot.Seat, new Vector3(dx - side * 0.045f, yB - 0.25f, mid - len * 0.05f), new Vector3(0.09f, 0.05f, len * 0.6f));
                    b.Box(Slot.Cabin, new Vector3(dx - side * 0.03f, yB - 0.29f, mid - len * 0.05f), new Vector3(0.06f, 0.06f, len * 0.6f));
                    b.Box(Slot.Seat, new Vector3(dx - side * 0.006f, yB - 0.08f, mid), new Vector3(0.012f, 0.13f, len * 0.78f));
                    b.Box(Slot.Chrome, new Vector3(dx - side * 0.022f, yB - 0.09f, za - len * 0.22f), new Vector3(0.02f, 0.028f, 0.11f));
                    b.Box(Slot.Trim, new Vector3(dx - side * 0.008f, FloorAt(s, mid) + 0.17f, za - (d == 0 ? 0.32f : 0.15f)), new Vector3(0.014f, 0.15f, 0.2f));
                    b.Box(Slot.Trim, new Vector3(dx - side * 0.07f, yB - 0.221f, za - len * 0.3f), new Vector3(0.05f, 0.008f, 0.1f));
                }
                // The belt down the B-pillar (following its lean), its anchor, and a grab handle over the door.
                var lo = Cabin(s, bp - 0.065f, 0.0f);
                var hi = Cabin(s, bp - 0.065f, 0.2f);
                lo.y = yB - 0.05f;
                lo.x = side * (Mathf.Abs(lo.x) - 0.04f);
                hi.x = side * (Mathf.Abs(hi.x) - 0.03f);
                Strut(b, Slot.Trim, lo, hi, 0.048f, 0.012f);
                b.Box(Slot.Chrome, hi + Vector3.down * 0.02f + Vector3.right * -side * 0.006f, new Vector3(0.022f, 0.045f, 0.055f));
                float gz = (s.zWT + bp) * 0.5f;
                var rail = Cabin(s, gz, 0.23f);
                b.Box(Slot.Cabin, new Vector3(side * (Mathf.Abs(rail.x) - 0.05f), rail.y - 0.06f, gz), new Vector3(0.025f, 0.03f, 0.2f));
            }

            // ---- sun visors under the headliner
            float vz = s.zWT - 0.13f;
            for (int k = -1; k <= 1; k += 2)
                b.Box(Slot.Cabin, new Vector3(k * 0.36f, RoofY(s, vz) - 0.055f, vz), new Vector3(0.4f, 0.02f, 0.17f), Quaternion.Euler(-6f, 0f, 0f));

            FilmPillars(b, s);
        }

        /// <summary>A box <paramref name="w"/> wide (along X) and <paramref name="d"/> deep from <paramref name="a"/> to <paramref name="c"/>.</summary>
        static void Strut(MB b, Slot slot, Vector3 a, Vector3 c, float w, float d)
        {
            var along = c - a;
            var rot = Quaternion.FromToRotation(Vector3.up, along.normalized);
            b.Box(slot, (a + c) * 0.5f, new Vector3(d, along.magnitude, w), rot);
        }

        /// <summary>
        /// The inside of every painted part of the greenhouse (A, B and C pillars, the rails, the window frames):
        /// the outer skin is one-sided, so from a seat you would see straight through it.
        /// </summary>
        static void FilmPillars(MB b, Spec s)
        {
            var cz = CabinSlices(s, 48);
            var cring = FullRing(CabHi, false);
            for (int i = 0; i < cz.Count - 1; i++)
                for (int j = 0; j < cring.Count - 1; j++)
                {
                    float zm = (cz[i] + cz[i + 1]) * 0.5f, um = (cring[j] + cring[j + 1]) * 0.5f;
                    var slot = CabinSlot(s, zm, um);
                    if (slot == Slot.Glass || slot == Slot.Roof) continue;
                    var c = new Vector3(0f, s.yBelt + 0.2f, zm);
                    Vector3 In(float z, float u)
                    {
                        var p = Cabin(s, z, u);
                        var axis = new Vector3(0f, s.yBelt + 0.2f, z);
                        return p + (axis - p).normalized * 0.014f;
                    }
                    var p00 = In(cz[i], cring[j]);
                    var p01 = In(cz[i], cring[j + 1]);
                    var p11 = In(cz[i + 1], cring[j + 1]);
                    var p10 = In(cz[i + 1], cring[j]);
                    Face(b, Slot.Cabin, p00, p01, p11, p10, c - (p00 + p11) * 0.5f);
                }
        }
    }
}
